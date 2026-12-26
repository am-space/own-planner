using System.IO.Compression;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OwnPlanner.Domain.Tasks;
using OwnPlanner.Infrastructure.Account;
using OwnPlanner.Infrastructure.Persistence;
using OwnPlanner.Infrastructure.Repositories;
using OwnPlanner.Infrastructure.Tasks;

namespace OwnPlanner.Infrastructure.Tests.Tasks;

public sealed class TaskColorPersistenceTests : IDisposable
{
	private const string PreviousMigration = "20261113021538_AddRecurringSuccessors";
	private static readonly DateOnly Date = new(2026, 11, 13);
	private static readonly DateTime CompletedAt = new(2026, 11, 14, 9, 0, 0, DateTimeKind.Utc);
	private readonly string _directory = Directory.CreateTempSubdirectory("ownplanner-colors-").FullName;
	private static CancellationToken Ct => TestContext.Current.CancellationToken;

	public void Dispose() => Directory.Delete(_directory, true);

	private async Task<Factory> CreateDatabase(string name)
	{
		var factory = new Factory(Path.Combine(_directory, name));
		await using var db = await factory.CreateAsync(Ct);
		await db.Database.MigrateAsync(Ct);
		return factory;
	}

	private static TaskItem Series(Guid listId, Guid? goalId = null)
	{
		var task = new TaskItem("Training", listId, goalId: goalId);
		task.ConfigureRecurrence(new(RecurrenceRule.Weekly(1, [DayOfWeek.Friday], DayOfWeek.Monday), Date, null,
			MissedOccurrencePolicy.RetainEachObligation));
		return task;
	}

	private static async Task<TaskItem> Add(Factory factory, Func<Guid, TaskItem> create)
	{
		await using var db = await factory.CreateAsync(Ct);
		var list = new TaskList("List");
		var task = create(list.Id);
		db.AddRange(list, task);
		await db.SaveChangesAsync(Ct);
		return task;
	}

	private static Task<bool> PutFact(Factory factory, TaskOccurrenceFact fact) =>
		new RecurringTaskStore(factory).ExecuteAsync(fact.Id.TaskId, async (tx, ct) => { await tx.PutFactAsync(fact, ct); return true; }, Ct);

	private static Task<TaskOccurrenceFact?> GetFact(Factory factory, Guid taskId) =>
		new RecurringTaskStore(factory).ReadAsync(taskId, (snapshot, ct) => snapshot.GetFactAsync(Date, ct), Ct);

	[Fact] // TASK-COLOR-01, TASK-COLOR-11
	public async Task UpgradeKeepsExistingDataAndNeverInventsSnapshots()
	{
		var factory = new Factory(Path.Combine(_directory, "upgrade.db"));
		Guid open = Guid.NewGuid(), done = Guid.NewGuid(), series = Guid.NewGuid(), list = Guid.NewGuid(), goal = Guid.NewGuid();
		var recurrence = RecurrenceStorage.Serialize(Series(list).Recurrence!);
		await using (var db = await factory.CreateAsync(Ct))
		{
			await db.GetService<IMigrator>().MigrateAsync(PreviousMigration, Ct);
			await db.Database.ExecuteSqlInterpolatedAsync($"""
				INSERT INTO TaskLists (Id, Title, IsArchived, IsSystem, CreatedAt, UpdatedAt)
				VALUES ({list}, {"List"}, {false}, {false}, {CompletedAt}, {CompletedAt})
				""", Ct);
			foreach (var (id, completed, rule) in new[] { (open, false, (string?)null), (done, true, null), (series, false, recurrence) })
				await db.Database.ExecuteSqlInterpolatedAsync($"""
					INSERT INTO TaskItems (Id, Title, IsCompleted, IsImportant, CreatedAt, UpdatedAt, DueAt, CompletedAt,
					 TaskListId, ActiveTaskListId, FocusAt, GoalId, Recurrence, RecurrenceRevision)
					VALUES ({id}, {"Original"}, {completed}, {true}, {CompletedAt}, {CompletedAt}, {CompletedAt},
					 {(completed ? CompletedAt : (DateTime?)null)}, {list}, {list}, {CompletedAt}, {goal}, {rule}, {0})
					""", Ct);
			await db.Database.ExecuteSqlInterpolatedAsync($"""
				INSERT INTO TaskOccurrenceFacts (TaskId, OccurrenceDate, Status, CompletedAt)
				VALUES ({series}, {Date}, {0}, {CompletedAt.ToString("O")})
				""", Ct);

			await db.Database.MigrateAsync(Ct);
			await db.Database.MigrateAsync(Ct); // Repeated per-user initialization
			(await db.Database.GetPendingMigrationsAsync(Ct)).Should().BeEmpty();
		}

		await using (var db = await factory.CreateAsync(Ct))
		{
			var tasks = await db.TaskItems.ToListAsync(Ct);
			tasks.Should().HaveCount(3).And.OnlyContain(t => t.Classification == TaskClassification.Undecided
				&& t.ClassificationAtCompletion == null && t.GoalIdAtCompletion == null && t.GoalId == goal
				&& t.UpdatedAt == CompletedAt && t.DueAt == CompletedAt && t.FocusAt == CompletedAt && t.IsImportant);
			tasks.Single(t => t.Id == done).CompletedAt.Should().Be(CompletedAt);
			tasks.Where(t => t.Id != done).Should().OnlyContain(t => !t.IsCompleted && t.CompletedAt == null);
			foreach (var task in tasks)
			{
				task.SetClassification(TaskClassification.Red);
				task.SetGoalId(Guid.NewGuid());
			}
			tasks.Single(t => t.Id == done).Complete();
			await db.SaveChangesAsync(Ct);
		}

		var old = (await new TaskItemRepository(factory).GetAsync(done, Ct))!;
		old.Classification.Should().Be(TaskClassification.Red);
		old.CompletedAt.Should().Be(CompletedAt);
		old.ClassificationAtCompletion.Should().BeNull(); old.GoalIdAtCompletion.Should().BeNull();
		(await GetFact(factory, series)).Should().Be(
			new TaskOccurrenceFact(new(series, Date), TaskOccurrenceStatus.Completed, CompletedAt));
	}

	[Theory] // TASK-COLOR-01, TASK-COLOR-09
	[InlineData(TaskClassification.Undecided, false)]
	[InlineData(TaskClassification.Green, true)]
	[InlineData(TaskClassification.Red, true)]
	[InlineData(TaskClassification.Excluded, false)]
	public async Task NewDatabaseRoundTripsCurrentAndCompletedValues(TaskClassification value, bool linked)
	{
		var factory = await CreateDatabase("new.db");
		Guid? goal = linked ? Guid.NewGuid() : null;
		var task = await Add(factory, list =>
		{
			var item = new TaskItem("Task", list, goalId: goal);
			item.SetClassification(value);
			item.Complete();
			return item;
		});

		var repository = new TaskItemRepository(factory);
		var saved = (await repository.GetAsync(task.Id, Ct))!;
		saved.Classification.Should().Be(value);
		saved.ClassificationAtCompletion.Should().Be(value); saved.GoalIdAtCompletion.Should().Be(goal);

		saved.Reopen();
		await repository.UpdateAsync(saved, Ct);
		var reopened = (await repository.GetAsync(task.Id, Ct))!;
		reopened.Classification.Should().Be(value);
		reopened.ClassificationAtCompletion.Should().BeNull(); reopened.GoalIdAtCompletion.Should().BeNull();
	}

	[Fact] // TASK-COLOR-10
	public async Task OccurrenceSnapshotsAreWrittenAndReadSymmetricallyIncludingSkipCorrection()
	{
		var factory = await CreateDatabase("facts.db");
		var goal = Guid.NewGuid();
		var task = await Add(factory, list => Series(list, goal));
		var id = new TaskOccurrenceId(task.Id, Date);

		await PutFact(factory, new(id, TaskOccurrenceStatus.Skipped));
		(await GetFact(factory, task.Id))!.ClassificationAtCompletion.Should().BeNull();

		var completed = new TaskOccurrenceFact(id, TaskOccurrenceStatus.Completed, CompletedAt, TaskClassification.Green, goal);
		await PutFact(factory, completed);
		(await GetFact(factory, task.Id)).Should().Be(completed);
	}

	[Fact] // TASK-COLOR-08
	public async Task RecoloringASeriesAdvancesItsRevisionOnlyWhenTheValueChanges()
	{
		var factory = await CreateDatabase("revision.db");
		var task = await Add(factory, list => Series(list));
		foreach (var expected in new[] { 1, 1 })
		{
			await using var db = await factory.CreateAsync(Ct);
			var current = await db.TaskItems.SingleAsync(Ct);
			current.SetClassification(TaskClassification.Green);
			await db.SaveChangesAsync(Ct);
			current.RecurrenceRevision.Should().Be(expected);
			current.UpdatedAt.Should().Be(task.UpdatedAt);
		}
		var stale = task;
		stale.SetTitle("Stale edit");
		var update = () => new TaskItemRepository(factory).UpdateAsync(stale, Ct);
		await update.Should().ThrowAsync<DbUpdateConcurrencyException>();
	}

	[Fact] // TASK-COLOR-12
	public async Task ExportContainsOnlyTheOwnersColorsAndSnapshots()
	{
		var first = await CreateDatabase("user-a.db");
		var second = await CreateDatabase("user-b.db");
		var goal = Guid.NewGuid();
		var own = await Add(first, list => { var t = new TaskItem("A", list, goalId: goal); t.SetClassification(TaskClassification.Green); t.Complete(); return t; });
		var ownSeries = await Add(first, list => Series(list, goal));
		var fact = new TaskOccurrenceFact(new(ownSeries.Id, Date), TaskOccurrenceStatus.Completed, CompletedAt, TaskClassification.Red, goal);
		await PutFact(first, fact);
		var foreign = await Add(second, list => { var t = new TaskItem("B", list); t.SetClassification(TaskClassification.Red); return t; });

		(await new TaskItemRepository(second).GetAsync(own.Id, Ct)).Should().BeNull();
		var foreignRead = () => GetFact(second, ownSeries.Id);
		await foreignRead.Should().ThrowAsync<KeyNotFoundException>();

		var export = await new AccountExportService(first).CreateExportAsync(Ct);
		try
		{
			var path = Path.Combine(_directory, "exported.db");
			using (var archive = ZipFile.OpenRead(export.FilePath))
				archive.GetEntry(AccountExportService.DatabaseEntryName)!.ExtractToFile(path);
			var exported = new Factory(path);
			var task = (await new TaskItemRepository(exported).GetAsync(own.Id, Ct))!;
			task.Classification.Should().Be(TaskClassification.Green);
			task.ClassificationAtCompletion.Should().Be(TaskClassification.Green); task.GoalIdAtCompletion.Should().Be(goal);
			(await GetFact(exported, ownSeries.Id)).Should().Be(fact);
			(await new TaskItemRepository(exported).GetAsync(foreign.Id, Ct)).Should().BeNull();
		}
		finally { File.Delete(export.FilePath); }
	}

	[Fact] // TASK-COLOR-11
	public void CentralAuthModelHasNoPlanningClassification()
	{
		using var auth = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseSqlite("Data Source=:memory:").Options);
		auth.Database.HasPendingModelChanges().Should().BeFalse();
		auth.Model.GetEntityTypes().SelectMany(e => e.GetProperties()).Select(p => p.Name)
			.Should().NotContain(name => name.Contains("Classification") || name.Contains("AtCompletion"));
	}

	private sealed class Factory(string path) : IPlannerDbContextFactory
	{
		public ValueTask<AppDbContext> CreateAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(new AppDbContext(
			new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options));
		public Task DeleteUserDatabaseAsync(string userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
	}
}
