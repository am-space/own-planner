using FluentAssertions;
using NSubstitute;
using OwnPlanner.Application.Calendar;
using OwnPlanner.Application.Planner;
using OwnPlanner.Application.Tasks.Recurrence;
using OwnPlanner.Domain.Tasks;
using OwnPlanner.Infrastructure.Planner;

namespace OwnPlanner.Infrastructure.Tests.Planner;

public partial class PlannerReadStoreTests
{
	private static TaskItem Colored(string title, Guid listId, TaskClassification color, bool important = false, bool completed = false)
	{
		var task = new TaskItem(title, listId, isImportant: important);
		task.SetClassification(color);
		if (completed) task.Complete();
		return task;
	}

	[Fact] // TASK-COLOR-04
	public async Task ClassificationFilter_CountsBeforePagingAndCombinesWithOtherFilters()
	{
		using var db = CreateDb(out var connection);
		await using var _ = connection;
		var ct = TestContext.Current.CancellationToken;
		var list = new TaskList("List"); var other = new TaskList("Other");
		db.AddRange(list, other);
		db.AddRange(Enumerable.Range(0, 26).Select(i => Colored($"Green {i}", list.Id, TaskClassification.Green, important: i == 0)));
		db.AddRange(Colored("Red", list.Id, TaskClassification.Red), Colored("Done", list.Id, TaskClassification.Green, completed: true),
			Colored("Undecided", other.Id, TaskClassification.Undecided), Colored("Excluded", other.Id, TaskClassification.Excluded));
		await db.SaveChangesAsync(ct);
		var store = new PlannerReadStore(new TestPlannerDbContextFactory(connection), Substitute.For<IPlanningCalendar>(), new RecurrenceCalculator());

		var first = await store.QueryTasksAsync(new(Classification: TaskClassification.Green), ct);
		var second = await store.QueryTasksAsync(new(Classification: TaskClassification.Green, Offset: 25), ct);
		(first.TotalCount, first.Items.Count, first.HasMore).Should().Be((26, 25, true));
		(second.TotalCount, second.Items.Count, second.HasMore).Should().Be((26, 1, false));
		first.Items.Concat(second.Items).Should().OnlyContain(t => t.Classification == TaskClassification.Green)
			.And.OnlyHaveUniqueItems(t => t.Id);
		var beyond = await store.QueryTasksAsync(new(Classification: TaskClassification.Green, Offset: 50), ct);
		(beyond.TotalCount, beyond.Items.Count).Should().Be((26, 0));

		(await store.QueryTasksAsync(new(ImportantOnly: true, TaskListId: list.Id, Search: "green", Classification: TaskClassification.Green), ct)).TotalCount.Should().Be(1);
		(await store.QueryTasksAsync(new(TaskListId: other.Id, Classification: TaskClassification.Green), ct)).TotalCount.Should().Be(0);
		(await store.QueryTasksAsync(new(Status: PlannerTaskStatus.All, Classification: TaskClassification.Green), ct)).TotalCount.Should().Be(27);
		(await store.QueryTasksAsync(new(Classification: TaskClassification.Undecided), ct)).Items.Should().ContainSingle(t => t.Title == "Undecided");
		(await store.QueryTasksAsync(new(Classification: TaskClassification.Excluded), ct)).Items.Should().ContainSingle(t => t.Title == "Excluded");
		(await store.QueryTasksAsync(new(), ct)).TotalCount.Should().Be(29);
	}

	[Fact] // TASK-COLOR-08, TASK-COLOR-09
	public async Task SeriesIsOneColoredRowAndDetailReadsTheRecordedSnapshot()
	{
		using var db = CreateDb(out var connection);
		await using var _ = connection;
		var ct = TestContext.Current.CancellationToken;
		var list = new TaskList("List"); var goal = Guid.NewGuid();
		var series = Colored("Series", list.Id, TaskClassification.Red);
		series.ConfigureRecurrence(new(RecurrenceRule.Weekly(1, [DayOfWeek.Monday, DayOfWeek.Friday], DayOfWeek.Monday),
			new(2026, 11, 13), null, MissedOccurrencePolicy.RetainEachObligation));
		var done = new TaskItem("Done", list.Id, goalId: goal);
		done.SetClassification(TaskClassification.Green); done.Complete();
		done.SetClassification(TaskClassification.Red); done.SetGoalId(null);
		db.AddRange(list, series, done);
		await db.SaveChangesAsync(ct);
		var calendar = Substitute.For<IPlanningCalendar>();
		calendar.ResolveAsync("today", Arg.Any<CancellationToken>()).Returns(
			PlanningCalendarResolver.Resolve("today", new(2026, 11, 15, 18, 0, 0, DateTimeKind.Utc), "UTC"));
		var store = new PlannerReadStore(new TestPlannerDbContextFactory(connection), calendar, new RecurrenceCalculator());

		var row = (await store.QueryTasksAsync(new(Classification: TaskClassification.Red), ct)).Items.Should().ContainSingle().Subject;
		row.Id.Should().Be(series.Id); row.Recurrence.Should().NotBeNull();
		(await store.GetTaskAsync(series.Id, ct))!.ClassificationAtCompletion.Should().BeNull();
		var detail = (await store.GetTaskAsync(done.Id, ct))!;
		detail.Classification.Should().Be(TaskClassification.Red); detail.GoalId.Should().BeNull();
		detail.ClassificationAtCompletion.Should().Be(TaskClassification.Green); detail.GoalIdAtCompletion.Should().Be(goal);
	}
}
