using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OwnPlanner.Application.Tasks;
using OwnPlanner.Domain.Tasks;
using OwnPlanner.Infrastructure.Persistence;
using OwnPlanner.Infrastructure.Repositories;

namespace OwnPlanner.Infrastructure.Tests.Tasks;

/// <summary>Saved results of ordinary task actions. Every read opens a new connection to a file database.</summary>
public sealed class TaskLifecycleTests : IAsyncLifetime
{
	private static readonly DateTime Deadline = new(2026, 9, 30, 15, 0, 0, DateTimeKind.Utc);
	private static readonly DateTime Focus = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
	private readonly string _directory = Directory.CreateTempSubdirectory("ownplanner-task-life-").FullName;
	private Factory _factory = null!;
	private static CancellationToken Ct => TestContext.Current.CancellationToken;
	private TaskItemService Service => new(new TaskItemRepository(_factory), new TaskListRepository(_factory));

	public async ValueTask InitializeAsync()
	{
		_factory = new(Path.Combine(_directory, "planner.db"));
		await using var db = await _factory.CreateAsync(Ct);
		await db.Database.MigrateAsync(Ct);
	}

	public ValueTask DisposeAsync()
	{
		Directory.Delete(_directory, true);
		return ValueTask.CompletedTask;
	}

	[Fact] // TASK-LIFE-01, TASK-LIFE-08, TASK-COLOR-09
	public async Task CompletingAndReopening_ChangeOnlyTheStatus_AndRepeatsChangeNothing()
	{
		var original = await CreateFullTaskAsync();

		await Service.CompleteAsync(original.Id, Ct);
		var completed = await ReadAsync(original.Id);
		completed.CompletedAt.Should().BeOnOrAfter(original.UpdatedAt);
		completed.Should().Be(original with
		{
			IsCompleted = true,
			CompletedAt = completed.CompletedAt,
			UpdatedAt = completed.UpdatedAt,
			ClassificationAtCompletion = original.Classification,
			GoalIdAtCompletion = original.GoalId,
		});

		await Task.Delay(20, Ct);
		await Service.CompleteAsync(original.Id, Ct);
		(await ReadAsync(original.Id)).Should().Be(completed);

		await Service.ReopenAsync(original.Id, Ct);
		var reopened = await ReadAsync(original.Id);
		reopened.Should().Be(original with { UpdatedAt = reopened.UpdatedAt });

		await Task.Delay(20, Ct);
		await Service.ReopenAsync(original.Id, Ct);
		(await ReadAsync(original.Id)).Should().Be(reopened);

		await Service.CompleteAsync(original.Id, Ct);
		var again = await ReadAsync(original.Id);
		again.IsCompleted.Should().BeTrue();
		again.CompletedAt.Should().BeAfter(completed.CompletedAt!.Value);
	}

	[Fact] // TASK-LIFE-04, TASK-COLOR-03
	public async Task Updates_ChangeOnlyTheRequestedDetail()
	{
		var before = await CreateFullTaskAsync();
		var id = before.Id;

		await Service.UpdateAsync(id, title: "New title", ct: Ct);
		before = await ExpectOnlyAsync(before with { Title = "New title" });

		foreach (var important in new[] { false, true })
		{
			await Service.UpdateAsync(id, isImportant: important, ct: Ct);
			before = await ExpectOnlyAsync(before with { IsImportant = important });
		}

		await Service.UpdateAsync(id, description: "   ", ct: Ct);
		before = await ExpectOnlyAsync(before with { Description = null });

		await Task.Delay(20, Ct);
		await Service.UpdateAsync(id, ct: Ct);
		(await ReadAsync(id)).Should().Be(before, "a request without changes keeps even the update time");
	}

	[Fact] // TASK-LIFE-04
	public async Task EditingACompletedTask_KeepsItsCompletion()
	{
		var id = (await CreateFullTaskAsync()).Id;
		await Service.CompleteAsync(id, Ct);
		var completed = await ReadAsync(id);

		await Service.UpdateAsync(id, title: "New title", ct: Ct);

		await ExpectOnlyAsync(completed with { Title = "New title" });
	}

	[Fact] // TASK-LIFE-07
	public async Task FocusDate_CanBeSetReplacedAndCleared_WithoutChangingTheDeadline()
	{
		var before = await CreateFullTaskAsync();
		foreach (var day in new DateTime?[] { new(2026, 10, 5), new(2026, 10, 6) })
		{
			await Service.SetFocusDateAsync(before.Id, day, Ct);
			before = await ExpectOnlyAsync(before with { FocusAt = day });
		}

		await Service.ClearFocusDateAsync(before.Id, Ct);

		(await ExpectOnlyAsync(before with { FocusAt = null })).DueAt.Should().Be(Deadline);
	}

	[Fact] // TASK-LIFE-11
	public async Task ArchivedList_RejectsNewTasksUntilUnarchived_AndKeepsItsTasksUsable()
	{
		var lists = new TaskListService(new TaskListRepository(_factory));
		var before = await CreateFullTaskAsync();
		await lists.ArchiveAsync(before.TaskListId, Ct);

		(await ReadAsync(before.Id)).Should().Be(before);
		var create = () => Service.CreateAsync("New task", before.TaskListId, ct: Ct);
		await create.Should().ThrowAsync<KeyNotFoundException>().WithMessage($"TaskList {before.TaskListId} is archived");
		(await Service.ListAsync(ct: Ct)).Should().ContainSingle().Which.Id.Should().Be(before.Id);

		await Service.UpdateAsync(before.Id, title: "New title", ct: Ct);
		before = await ExpectOnlyAsync(before with { Title = "New title" });
		await Service.CompleteAsync(before.Id, Ct);
		var completed = await ReadAsync(before.Id);
		completed.IsCompleted.Should().BeTrue();
		completed.TaskListId.Should().Be(before.TaskListId);

		await lists.UnarchiveAsync(before.TaskListId, Ct);
		var created = await create();
		(await Service.ListByTaskListAsync(before.TaskListId, ct: Ct)).Select(x => x.Id).Should().BeEquivalentTo([before.Id, created.Id]);
	}

	[Fact] // TASK-LIFE-05, TASK-LIFE-12
	public async Task DeadlineKind_ChangesOnlyWithTheDeadline()
	{
		var before = await CreateFullTaskAsync();
		var id = before.Id;
		before.DueAtIsDateOnly.Should().BeFalse();
		var day = new DateTime(2026, 10, 5, 0, 0, 0, DateTimeKind.Utc);

		await Service.UpdateAsync(id, dueAt: day, ct: Ct, dueAtIsDateOnly: true);
		before = await ExpectOnlyAsync(before with { DueAt = day, DueAtIsDateOnly = true });
		await Service.UpdateAsync(id, title: "New title", ct: Ct);
		before = await ExpectOnlyAsync(before with { Title = "New title" });
		await Service.UpdateAsync(id, dueAt: day, ct: Ct);
		before = await ExpectOnlyAsync(before with { DueAtIsDateOnly = false });
		await Service.UpdateAsync(id, dueAt: day.AddDays(1), ct: Ct, dueAtIsDateOnly: true);
		before = await ExpectOnlyAsync(before with { DueAt = day.AddDays(1), DueAtIsDateOnly = true });
		await Service.UpdateAsync(id, ct: Ct, clearDueAt: true);
		await ExpectOnlyAsync(before with { DueAt = null, DueAtIsDateOnly = false });

		var created = await Service.CreateAsync("Date only", before.TaskListId, dueAt: day, ct: Ct, dueAtIsDateOnly: true);
		created.DueAtIsDateOnly.Should().BeTrue();
		(await ReadAsync(created.Id)).Should().Be(created);
	}

	[Fact] // TASK-LIFE-12
	public async Task Upgrade_MarksOnlyMidnightDeadlinesAsDateOnly_AndKeepsEverythingElse()
	{
		var factory = new Factory(Path.Combine(_directory, "upgrade.db"));
		var midnight = new DateTime(2026, 10, 5, 0, 0, 0, DateTimeKind.Utc);
		var saved = new DateTime(2026, 9, 1, 8, 15, 30, DateTimeKind.Utc).AddTicks(1234567);
		var list = Guid.NewGuid();
		(Guid Id, DateTime? DueAt, bool Completed, bool Trashed, bool DateOnly)[] rows =
		[
			(Guid.NewGuid(), midnight, false, false, true),
			(Guid.NewGuid(), midnight, true, false, true),
			(Guid.NewGuid(), midnight, false, true, true),
			(Guid.NewGuid(), new(2026, 9, 30, 22, 30, 0, DateTimeKind.Utc), false, false, false),
			(Guid.NewGuid(), midnight.AddSeconds(1), false, false, false),
			(Guid.NewGuid(), midnight.AddTicks(1), false, false, false),
			(Guid.NewGuid(), null, false, false, false),
		];
		await using (var db = await factory.CreateAsync(Ct))
		{
			await db.GetService<IMigrator>().MigrateAsync("20261225183957_AddTaskColors", Ct);
			await db.Database.ExecuteSqlInterpolatedAsync($"""
				INSERT INTO TaskLists (Id, Title, IsArchived, IsSystem, CreatedAt, UpdatedAt)
				VALUES ({list}, {"List"}, {false}, {false}, {saved}, {saved})
				""", Ct);
			foreach (var row in rows)
				await db.Database.ExecuteSqlInterpolatedAsync($"""
					INSERT INTO TaskItems (Id, Title, IsCompleted, IsImportant, CreatedAt, UpdatedAt, DueAt, CompletedAt, TrashedAt,
					 TaskListId, ActiveTaskListId, FocusAt, Classification, RecurrenceRevision)
					VALUES ({row.Id}, {"Original"}, {row.Completed}, {true}, {saved}, {saved}, {row.DueAt},
					 {(row.Completed ? saved : (DateTime?)null)}, {(row.Trashed ? saved : (DateTime?)null)},
					 {list}, {(row.Trashed ? (Guid?)null : list)}, {midnight}, {1}, {0})
					""", Ct);
			await db.Database.MigrateAsync(Ct);
		}

		await using var upgraded = await factory.CreateAsync(Ct);
		var tasks = await upgraded.TaskItems.AsNoTracking().ToListAsync(Ct);
		tasks.Should().HaveCount(rows.Length).And.OnlyContain(t => t.Title == "Original" && t.IsImportant && t.CreatedAt == saved
			&& t.UpdatedAt == saved && t.FocusAt == midnight && t.TaskListId == list && t.Classification == TaskClassification.Green);
		foreach (var row in rows)
		{
			var task = tasks.Single(t => t.Id == row.Id);
			task.DueAt.Should().Be(row.DueAt);
			task.DueAtIsDateOnly.Should().Be(row.DateOnly, "the deadline was {0:O}", row.DueAt);
			task.IsCompleted.Should().Be(row.Completed);
			task.CompletedAt.Should().Be(row.Completed ? saved : null);
			task.TrashedAt.Should().Be(row.Trashed ? saved : null);
		}
	}

	private async Task<TaskItemDto> CreateFullTaskAsync()
	{
		var list = new TaskList("List");
		await using (var db = await _factory.CreateAsync(Ct))
		{
			db.Add(list);
			await db.SaveChangesAsync(Ct);
		}
		var created = await Service.CreateAsync("Task", list.Id, "Details", Deadline, true, Guid.NewGuid(), Ct, TaskClassification.Green);
		await Service.SetFocusDateAsync(created.Id, Focus, Ct);
		return await ReadAsync(created.Id);
	}

	private async Task<TaskItemDto> ReadAsync(Guid id) => (await Service.GetAsync(id, Ct))!;

	/// <summary>Compares every detail except the update time, and returns the saved task.</summary>
	private async Task<TaskItemDto> ExpectOnlyAsync(TaskItemDto expected)
	{
		var saved = await ReadAsync(expected.Id);
		saved.Should().Be(expected with { UpdatedAt = saved.UpdatedAt });
		return saved;
	}

	private sealed class Factory(string path) : IPlannerDbContextFactory
	{
		public ValueTask<AppDbContext> CreateAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(new AppDbContext(
			new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options));
		public Task DeleteUserDatabaseAsync(string userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
	}
}
