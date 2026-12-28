using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using OwnPlanner.Application.Calendar;
using OwnPlanner.Application.Tasks;
using OwnPlanner.Application.Tasks.Recurrence;
using OwnPlanner.Domain.Tasks;
using OwnPlanner.Infrastructure.Persistence;
using OwnPlanner.Infrastructure.Repositories;
using OwnPlanner.Infrastructure.Tasks;
using OwnPlanner.Infrastructure.WeeklyReviews;

namespace OwnPlanner.Infrastructure.Tests.Tasks;

/// <summary>Real application operations against a file database; every repository call opens its own connection.</summary>
public sealed class TaskColorOperationTests : IAsyncLifetime
{
	private static readonly DateOnly Friday = new(2026, 11, 13);
	private readonly string _directory = Directory.CreateTempSubdirectory("ownplanner-color-ops-").FullName;
	private readonly Clock _clock = new(new(2026, 11, 15, 18, 0, 0, DateTimeKind.Utc));
	private Factory _factory = null!;
	private static CancellationToken Ct => TestContext.Current.CancellationToken;
	private TaskItemRepository Repository => new(_factory);
	private RecurringTaskStore Store => new(_factory);
	private RecurringTaskLifecycle Lifecycle => new(Store, new PlanningCalendar(new WeeklyReviewStore(_factory), _clock), new RecurrenceCalculator());
	private TaskItemService Service => new(Repository, new TaskListRepository(_factory), Lifecycle);

	public async ValueTask InitializeAsync()
	{
		_factory = new(Path.Combine(_directory, "planner.db"));
		await using var db = await _factory.CreateAsync(Ct);
		await db.Database.MigrateAsync(Ct);
	}
	public ValueTask DisposeAsync() { Directory.Delete(_directory, true); return ValueTask.CompletedTask; }

	private async Task<TaskList> SeedList(bool archived = false)
	{
		var list = new TaskList("List");
		if (archived) list.Archive();
		await using var db = await _factory.CreateAsync(Ct);
		db.Add(list); await db.SaveChangesAsync(Ct); return list;
	}
	private async Task<TaskItem> Seed(Guid listId, Guid? goalId = null, bool series = false, TaskClassification color = TaskClassification.Undecided, DateOnly? end = null)
	{
		var task = new TaskItem("Task", listId, goalId: goalId);
		task.SetClassification(color);
		if (series) task.ConfigureRecurrence(new(RecurrenceRule.Weekly(1, [DayOfWeek.Friday], DayOfWeek.Monday), Friday, end,
			MissedOccurrencePolicy.RetainEachObligation));
		await using var db = await _factory.CreateAsync(Ct);
		db.Add(task); await db.SaveChangesAsync(Ct); return task;
	}
	private async Task<TaskItem> Get(Guid id) => (await Repository.GetAsync(id, Ct))!;
	private Task<TaskOccurrenceFact?> Fact(Guid id, DateOnly date) => Store.ReadAsync(id, (s, ct) => s.GetFactAsync(date, ct), Ct);

	[Fact] // TASK-COLOR-03
	public async Task ChoosingAColorKeepsUpdatedAtAndListOrder()
	{
		var list = await SeedList();
		var older = await Seed(list.Id); await Seed(list.Id); await Seed(list.Id);
		var before = (await Service.ListPagedAsync(false, false, 0, 25, Ct)).Items;

		await Service.SetClassificationAsync(older.Id, TaskClassification.Green, Ct);

		(await Service.ListPagedAsync(false, false, 0, 25, Ct)).Items.Should().Equal(
			before.Select(t => t.Id == older.Id ? t with { Classification = TaskClassification.Green } : t));
	}

	[Fact] // TASK-COLOR-02, TASK-COLOR-12
	public async Task EditsWithoutAColorKeepIt()
	{
		var list = await SeedList(); var other = await SeedList();
		var task = await Seed(list.Id, color: TaskClassification.Red);
		await Service.UpdateAsync(task.Id, "New", "Details", _clock.Now, true, Guid.NewGuid(), false, Ct);
		await Service.UpdateAsync(task.Id, clearGoalId: true, ct: Ct);
		await Service.SetFocusDateAsync(task.Id, _clock.Now.Date, Ct);
		await Service.ClearFocusDateAsync(task.Id, Ct);
		await Service.AssignToListAsync(task.Id, other.Id, Ct);
		var saved = await Get(task.Id);
		saved.Classification.Should().Be(TaskClassification.Red);
		saved.Title.Should().Be("New"); saved.IsImportant.Should().BeTrue(); saved.TaskListId.Should().Be(other.Id);
	}

	[Fact] // TASK-COLOR-12
	public async Task ArchivedListAllowsRecoloringButTrashAndMissingTasksDoNot()
	{
		var archived = await SeedList(archived: true); var list = await SeedList();
		var labelled = await Seed(archived.Id);
		(await Service.SetClassificationAsync(labelled.Id, TaskClassification.Excluded, Ct)).Classification.Should().Be(TaskClassification.Excluded);
		await using (var db = await _factory.CreateAsync(Ct))
			(await db.TaskLists.SingleAsync(l => l.Id == archived.Id, Ct)).IsArchived.Should().BeTrue();

		var trashed = await Seed(list.Id, color: TaskClassification.Green);
		await Service.CompleteAsync(trashed.Id, Ct);
		await Service.DeleteAsync(trashed.Id, Ct);
		foreach (var id in new[] { trashed.Id, Guid.NewGuid() })
		{
			var recolor = () => Service.SetClassificationAsync(id, TaskClassification.Red, Ct);
			(await recolor.Should().ThrowAsync<KeyNotFoundException>()).WithMessage($"Task {id} not found");
		}
		await Service.RestoreAsync(trashed.Id, Ct);
		var restored = await Get(trashed.Id);
		restored.Classification.Should().Be(TaskClassification.Green);
		restored.ClassificationAtCompletion.Should().Be(TaskClassification.Green);
	}

	[Fact] // TASK-COLOR-09, TASK-LIFE-01, TASK-LIFE-08
	public async Task CompletionSnapshotSurvivesLaterEditsAndReopeningClearsIt()
	{
		var list = await SeedList(); var goal = Guid.NewGuid();
		var task = await Seed(list.Id, goal, color: TaskClassification.Green);
		await Service.CompleteAsync(task.Id, Ct);
		var completed = await Get(task.Id);
		await Service.SetClassificationAsync(task.Id, TaskClassification.Red, Ct);
		await Service.UpdateAsync(task.Id, clearGoalId: true, ct: Ct);
		await Service.CompleteAsync(task.Id, Ct);
		var saved = (await Service.GetAsync(task.Id, Ct))!;
		saved.Classification.Should().Be(TaskClassification.Red); saved.GoalId.Should().BeNull();
		saved.ClassificationAtCompletion.Should().Be(TaskClassification.Green); saved.GoalIdAtCompletion.Should().Be(goal);
		saved.CompletedAt.Should().Be(completed.CompletedAt);

		await Service.ReopenAsync(task.Id, Ct);
		(await Service.GetAsync(task.Id, Ct))!.ClassificationAtCompletion.Should().BeNull();
		await Service.CompleteAsync(task.Id, Ct);
		var again = (await Service.GetAsync(task.Id, Ct))!;
		again.ClassificationAtCompletion.Should().Be(TaskClassification.Red); again.GoalIdAtCompletion.Should().BeNull();
	}

	[Theory] // TASK-COLOR-03, TASK-COLOR-09
	[InlineData("title")]
	[InlineData("goal")]
	[InlineData("color")]
	[InlineData("complete")]
	[InlineData("reopen")]
	public async Task WriterWaitsForAnOpenEditAndThenUsesTheCurrentRow(string edit)
	{
		var list = await SeedList(); var goal = Guid.NewGuid();
		var task = await Seed(list.Id, goal, color: TaskClassification.Green);
		if (edit == "reopen") await Service.CompleteAsync(task.Id, Ct);
		using var entered = new ManualResetEventSlim(); using var release = new ManualResetEventSlim();
		// The first writer has read the row and holds its transaction while the second one starts.
		var first = Task.Run(() => Repository.MutateAsync(task.Id, item =>
		{
			item.SetDescription("First writer"); item.SetClassification(TaskClassification.Red);
			entered.Set(); release.Wait(Ct);
		}, ct: Ct), Ct);
		entered.Wait(Ct);
		var newGoal = Guid.NewGuid();
		var second = Task.Run(() => edit switch
		{
			"title" => Service.UpdateAsync(task.Id, title: "Second writer", ct: Ct),
			"goal" => Service.UpdateAsync(task.Id, goalId: newGoal, ct: Ct),
			"color" => Service.SetClassificationAsync(task.Id, TaskClassification.Excluded, Ct),
			"complete" => Service.CompleteAsync(task.Id, Ct),
			_ => Service.ReopenAsync(task.Id, Ct)
		}, Ct);
		try
		{
			await Task.Delay(200, Ct);
			second.IsCompleted.Should().BeFalse("the current row is reserved by the first writer");
		}
		finally { release.Set(); }
		await Task.WhenAll(first, second);

		var saved = await Get(task.Id);
		saved.Description.Should().Be("First writer");
		saved.Title.Should().Be(edit == "title" ? "Second writer" : "Task");
		saved.GoalId.Should().Be(edit == "goal" ? newGoal : goal);
		saved.Classification.Should().Be(edit == "color" ? TaskClassification.Excluded : TaskClassification.Red);
		saved.IsCompleted.Should().Be(edit == "complete");
		saved.ClassificationAtCompletion.Should().Be(edit == "complete" ? TaskClassification.Red : null);
		saved.GoalIdAtCompletion.Should().Be(edit == "complete" ? goal : null);
	}

	[Fact] // TASK-COLOR-03, TASK-COLOR-09
	public async Task CompetingServiceEditsNeverLoseAFieldOrTheSnapshot()
	{
		var list = await SeedList();
		for (var round = 0; round < 10; round++)
		{
			var oldGoal = Guid.NewGuid(); var newGoal = Guid.NewGuid();
			var task = await Seed(list.Id, oldGoal, color: TaskClassification.Green);
			await Task.WhenAll(
				Task.Run(() => Service.CompleteAsync(task.Id, Ct), Ct),
				Task.Run(() => Service.UpdateAsync(task.Id, title: "Renamed", ct: Ct), Ct),
				Task.Run(() => Service.UpdateAsync(task.Id, goalId: newGoal, ct: Ct), Ct),
				Task.Run(() => Service.SetClassificationAsync(task.Id, TaskClassification.Red, Ct), Ct));
			var saved = await Get(task.Id);
			(saved.Title, saved.GoalId, saved.Classification, saved.IsCompleted).Should().Be(("Renamed", newGoal, TaskClassification.Red, true));
			saved.ClassificationAtCompletion.Should().BeOneOf(TaskClassification.Green, TaskClassification.Red);
			new Guid?[] { oldGoal, newGoal }.Should().Contain(saved.GoalIdAtCompletion);
		}
	}

	[Fact] // TASK-COLOR-08, TASK-COLOR-10
	public async Task EachOccurrenceKeepsItsOwnSnapshotThroughRetryRecolorAndSeriesEnd()
	{
		var list = await SeedList(); var goal = Guid.NewGuid(); var newGoal = Guid.NewGuid(); var next = Friday.AddDays(7);
		var task = await Seed(list.Id, goal, series: true, color: TaskClassification.Green);
		var first = await Lifecycle.CompleteOccurrenceAsync(new(task.Id, Friday), ct: Ct);
		(first.ClassificationAtCompletion, first.GoalIdAtCompletion).Should().Be((TaskClassification.Green, goal));

		await Service.SetClassificationAsync(task.Id, TaskClassification.Red, Ct);
		await Service.UpdateAsync(task.Id, goalId: newGoal, ct: Ct);
		(await Lifecycle.CompleteOccurrenceAsync(new(task.Id, Friday), ct: Ct)).Should().Be(first);
		var second = await Lifecycle.CompleteOccurrenceAsync(new(task.Id, next), ct: Ct);
		(second.ClassificationAtCompletion, second.GoalIdAtCompletion).Should().Be((TaskClassification.Red, newGoal));

		await Service.CompleteAsync(task.Id, Ct);
		var parent = await Get(task.Id);
		parent.IsCompleted.Should().BeTrue();
		parent.ClassificationAtCompletion.Should().BeNull("ending a series is not a completion");
		(await Fact(task.Id, Friday)).Should().Be(first); (await Fact(task.Id, next)).Should().Be(second);
		var history = await new TaskOccurrenceHistory(new PlanningWorkStore(_factory), new PlanningCalendar(new WeeklyReviewStore(_factory), _clock))
			.QueryAsync(new(OccurrenceHistoryBasis.ScheduledDate, new(Friday, next.AddDays(1)), TaskId: task.Id), Ct);
		history.Items.Select(i => i.Fact).Should().Equal(first, second);
	}

	[Fact] // TASK-COLOR-10
	public async Task SkipCorrectionRecordsValuesKnownWhenItIsRegistered()
	{
		var list = await SeedList(); var goal = Guid.NewGuid();
		var task = await Seed(list.Id, goal, series: true, color: TaskClassification.Green);
		await Store.ExecuteAsync(task.Id, async (tx, ct) => { await tx.PutFactAsync(new(new(task.Id, Friday), TaskOccurrenceStatus.Skipped), ct); return true; }, Ct);
		await Service.SetClassificationAsync(task.Id, TaskClassification.Excluded, Ct);
		var reported = _clock.Now.AddDays(-2);

		await Lifecycle.CompleteOccurrenceAsync(new(task.Id, Friday), reported, Ct);

		(await Fact(task.Id, Friday)).Should().Be(new TaskOccurrenceFact(new(task.Id, Friday), TaskOccurrenceStatus.Completed,
			reported, TaskClassification.Excluded, goal));
	}

	[Fact] // TASK-COLOR-08
	public async Task SuccessorCopiesOnlyTheCurrentColorAndEarlierFactsStay()
	{
		var list = await SeedList();
		var task = await Seed(list.Id, series: true, color: TaskClassification.Green);
		var fact = await Lifecycle.CompleteOccurrenceAsync(new(task.Id, Friday), ct: Ct);
		await Service.SetClassificationAsync(task.Id, TaskClassification.Red, Ct);
		var successors = new RecurringTaskSuccessors(Store);
		var request = new RecurringSuccessorRequest(RecurringSuccessorKind.Replace, new(2026, 11, 16), RecurrenceRule.Weekly(1, [DayOfWeek.Monday], DayOfWeek.Monday));
		var stale = await successors.PreviewAsync(task.Id, request, Ct);
		await Service.SetClassificationAsync(task.Id, TaskClassification.Excluded, Ct);
		var apply = () => successors.ApplyAsync(task.Id, Guid.NewGuid(), request, stale.PreviewToken, ct: Ct);
		await apply.Should().ThrowAsync<InvalidOperationException>("recoloring is a series change");

		var fresh = await successors.PreviewAsync(task.Id, request, Ct);
		var result = await successors.ApplyAsync(task.Id, Guid.NewGuid(), request, fresh.PreviewToken, ct: Ct);

		var next = await Get(result.SuccessorTaskId);
		next.Classification.Should().Be(TaskClassification.Excluded);
		next.ClassificationAtCompletion.Should().BeNull();
		(await Fact(task.Id, Friday)).Should().Be(fact); (await Fact(next.Id, Friday)).Should().BeNull();
	}

	private sealed class Clock(DateTime now) : TimeProvider
	{
		public DateTime Now { get; } = now;
		public override DateTimeOffset GetUtcNow() => new(Now);
	}
	private sealed class Factory(string path) : IPlannerDbContextFactory
	{
		public ValueTask<AppDbContext> CreateAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(new AppDbContext(
			new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options));
		public Task DeleteUserDatabaseAsync(string userId, CancellationToken cancellationToken = default) => Task.CompletedTask;
	}
}
