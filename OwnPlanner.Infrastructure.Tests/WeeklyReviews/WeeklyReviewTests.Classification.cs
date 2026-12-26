using FluentAssertions;
using OwnPlanner.Application.Tasks;
using OwnPlanner.Application.WeeklyReviews;
using OwnPlanner.Domain.Tasks;
using OwnPlanner.Infrastructure.Repositories;

namespace OwnPlanner.Infrastructure.Tests.WeeklyReviews;

public sealed partial class WeeklyReviewTests
{
	private TaskItemService Tasks => new(new TaskItemRepository(_factory), new TaskListRepository(_factory));

	[Fact] // TASK-COLOR-03
	public async Task OrdinaryTaskRecoloredDuringAnOpenReviewStillCompletesWithTheNewColor()
	{
		await Enable(); var task = await Seed();
		var view = await Service.OpenAsync(ct: Ct);
		var revision = view.Report.Tasks.Single(t => t.Id == task.Id).Revision;
		await Tasks.SetClassificationAsync(task.Id, TaskClassification.Green, Ct);

		var result = await Actions.ApplyAsync(view.Review.Id, task.Id, revision, "complete", ct: Ct);

		result.Applied.Should().BeTrue();
		result.Task!.ClassificationAtCompletion.Should().Be(TaskClassification.Green);
	}

	[Fact] // TASK-COLOR-03, TASK-COLOR-10
	public async Task RecoloredSeriesNeedsARefreshedGuardThenRecordsTheNewColorAndGoal()
	{
		await Enable(); var goal = await SeedActiveGoal(); var series = await SeedSeries(goalId: goal.Id);
		var view = await Service.OpenAsync(ct: Ct);
		var stale = view.Report.Occurrences!.Items[0];
		await Tasks.SetClassificationAsync(series.Id, TaskClassification.Red, Ct);

		var refused = await ApplyOccurrence(view.Review.Id, stale);
		refused.Applied.Should().BeFalse(); refused.Occurrence.Should().BeNull();

		var fresh = (await Service.OccurrencesAsync(view.Review.Id, series.Id, ct: Ct)).Items[0];
		fresh.Work.OccurrenceDate.Should().Be(stale.Work.OccurrenceDate);
		var applied = await ApplyOccurrence(view.Review.Id, fresh);
		applied.Applied.Should().BeTrue();
		applied.Occurrence!.ClassificationAtCompletion.Should().Be(TaskClassification.Red);
		applied.Occurrence.GoalIdAtCompletion.Should().Be(goal.Id);
	}
}
