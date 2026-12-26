using FluentAssertions;
using NSubstitute;
using OwnPlanner.Application.Calendar;
using OwnPlanner.Application.Tasks.Recurrence;
using OwnPlanner.Domain.Tasks;

namespace OwnPlanner.Application.Tests.Tasks;

public sealed class RecurringTaskLifecycleTests
{
	[Theory]
	[InlineData(DateTimeKind.Local, -1)]
	[InlineData(DateTimeKind.Unspecified, -1)]
	[InlineData(DateTimeKind.Utc, 1)]
	public async Task InvalidReportedTimeFailsBeforeOpeningAWriteTransaction(DateTimeKind kind, int hours)
	{
		var ct = TestContext.Current.CancellationToken;
		var now = new DateTime(2026, 11, 15, 18, 0, 0, DateTimeKind.Utc);
		var calendar = Substitute.For<IPlanningCalendar>();
		calendar.ResolveAsync("today", ct).Returns(PlanningCalendarResolver.Resolve("today", now, "UTC"));
		var store = Substitute.For<IRecurringTaskStore>();
		var service = new RecurringTaskLifecycle(store, calendar, new RecurrenceCalculator());
		var action = () => service.CompleteOccurrenceAsync(new(Guid.NewGuid(), new(2026, 11, 13)), DateTime.SpecifyKind(now.AddHours(hours), kind), ct);
		await action.Should().ThrowAsync<ArgumentException>();
		store.ReceivedCalls().Should().BeEmpty();
		await calendar.Received(1).ResolveAsync("today", ct);
	}

	[Fact] // TASK-COLOR-10
	public async Task OccurrenceCompletionRecordsCurrentColorAndGoalOnceAndCancellationRecordsNone()
	{
		var ct = TestContext.Current.CancellationToken;
		var now = new DateTime(2026, 11, 15, 18, 0, 0, DateTimeKind.Utc);
		var calendar = Substitute.For<IPlanningCalendar>();
		calendar.ResolveAsync("today", ct).Returns(PlanningCalendarResolver.Resolve("today", now, "UTC"));
		var goal = Guid.NewGuid();
		var task = new TaskItem("Training", Guid.NewGuid(), goalId: goal);
		task.SetClassification(TaskClassification.Green);
		task.ConfigureRecurrence(new(RecurrenceRule.Weekly(1, [DayOfWeek.Friday], DayOfWeek.Monday), new(2026, 11, 13), null,
			MissedOccurrencePolicy.RetainEachObligation));
		var facts = new Dictionary<DateOnly, TaskOccurrenceFact>();
		var tx = Substitute.For<IRecurringTaskTransaction>();
		tx.Task.Returns(task); tx.ListAvailable.Returns(true);
		tx.GetFactAsync(Arg.Any<DateOnly>(), ct).Returns(call => facts.GetValueOrDefault(call.ArgAt<DateOnly>(0)));
		tx.PutFactAsync(Arg.Any<TaskOccurrenceFact>(), ct).Returns(call =>
		{
			var fact = call.ArgAt<TaskOccurrenceFact>(0); facts[fact.Id.OccurrenceDate] = fact; return Task.CompletedTask;
		});
		var store = Substitute.For<IRecurringTaskStore>();
		store.ExecuteAsync(task.Id, Arg.Any<Func<IRecurringTaskTransaction, CancellationToken, Task<TaskOccurrenceFact>>>(), ct)
			.Returns(call => call.ArgAt<Func<IRecurringTaskTransaction, CancellationToken, Task<TaskOccurrenceFact>>>(1)(tx, ct));
		var service = new RecurringTaskLifecycle(store, calendar, new RecurrenceCalculator());

		var first = await service.CompleteOccurrenceAsync(new(task.Id, new(2026, 11, 13)), now.AddDays(-1), ct);
		first.ClassificationAtCompletion.Should().Be(TaskClassification.Green); first.GoalIdAtCompletion.Should().Be(goal);
		task.SetClassification(TaskClassification.Red); task.SetGoalId(null);
		(await service.CompleteOccurrenceAsync(new(task.Id, new(2026, 11, 13)), null, ct)).Should().Be(first);
		var cancelled = await service.CancelOccurrenceAsync(new(task.Id, new(2026, 11, 20)), ct);
		cancelled.ClassificationAtCompletion.Should().BeNull(); cancelled.GoalIdAtCompletion.Should().BeNull();
	}
}
