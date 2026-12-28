using FluentAssertions;
using OwnPlanner.Domain.Tasks;

namespace OwnPlanner.Domain.Tests.Tasks;

public class TaskItemTests
{
	[Fact] // TASK-LIFE-02
	public void Ctor_Valid_SetsProperties()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem(" title ", listId, " desc ");
		t.Title.Should().Be("title");
		t.Description.Should().Be("desc");
		t.TaskListId.Should().Be(listId);
		t.ActiveTaskListId.Should().Be(listId);
		t.TrashedAt.Should().BeNull();
		t.IsCompleted.Should().BeFalse();
		t.CreatedAt.Should().BeOnOrBefore(t.UpdatedAt);
	}

	[Fact]
	public void Trash_ThenRestore_PreservesDestinationAndState()
	{
		var listId = Guid.NewGuid();
		var task = new TaskItem("task", listId, "description", isImportant: true);
		task.Complete();

		task.Trash();
		var trashedAt = task.TrashedAt;
		task.Trash();

		task.TrashedAt.Should().Be(trashedAt);
		task.ActiveTaskListId.Should().BeNull();
		task.TaskListId.Should().Be(listId);
		task.IsCompleted.Should().BeTrue();
		task.Description.Should().Be("description");

		task.Restore();
		task.Restore();
		task.TrashedAt.Should().BeNull();
		task.ActiveTaskListId.Should().Be(listId);
	}

	[Fact]
	public void AssignToList_WhenTrashed_IsRejected()
	{
		var task = new TaskItem("task", Guid.NewGuid());
		task.Trash();

		var act = () => task.AssignToList(Guid.NewGuid());

		act.Should().Throw<InvalidOperationException>().WithMessage("*restored*");
	}

	[Fact] // TASK-LIFE-03
	public void Ctor_EmptyTitle_Throws()
	{
		var listId = Guid.NewGuid();
		var act = () => new TaskItem("", listId);
		act.Should().Throw<ArgumentException>();
	}

	[Fact] // TASK-LIFE-01, TASK-LIFE-08
	public void Complete_Then_Reopen_Idempotent()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("x", listId);
		t.Complete();
		var completedAt = t.CompletedAt;

		t.Complete();
		t.CompletedAt.Should().Be(completedAt);

		t.Reopen();
		t.IsCompleted.Should().BeFalse();
		t.CompletedAt.Should().BeNull();

		t.Reopen();
		t.IsCompleted.Should().BeFalse();
	}

	[Fact]
	public void Setters_Update_UpdatedAt_Monotonically()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("x", listId);
		var before = t.UpdatedAt;
		t.SetDescription("a");
		t.UpdatedAt.Should().BeOnOrAfter(before);
	}

	[Fact]
	public void SetTitle_ValidTitle_UpdatesTitle()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("Original Title", listId);
		var before = t.UpdatedAt;

		t.SetTitle(" New Title ");

		t.Title.Should().Be("New Title");
		t.UpdatedAt.Should().BeOnOrAfter(before);
	}

	[Fact] // TASK-LIFE-06
	public void SetTitle_EmptyTitle_Throws()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("Title", listId);

		var act = () => t.SetTitle("");

		act.Should().Throw<ArgumentException>();
	}

	[Fact]
	public void SetDescription_ValidDescription_UpdatesDescription()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("Title", listId);
		var before = t.UpdatedAt;

		t.SetDescription(" New Description ");

		t.Description.Should().Be("New Description");
		t.UpdatedAt.Should().BeOnOrAfter(before);
	}

	[Fact] // TASK-LIFE-04
	public void SetDescription_EmptyString_SetsToNull()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("Title", listId, "Original Description");

		t.SetDescription("   ");

		t.Description.Should().BeNull();
	}

	[Fact]
	public void SetDueAt_ValidDate_UpdatesDueDate()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("Title", listId);
		var dueDate = new DateTime(2024, 12, 31, 10, 30, 0);
		var before = t.UpdatedAt;

		t.SetDueAt(dueDate);

		t.DueAt.Should().NotBeNull();
		t.DueAt!.Value.Year.Should().Be(2024);
		t.DueAt.Value.Month.Should().Be(12);
		t.DueAt.Value.Day.Should().Be(31);
		t.DueAt.Value.Kind.Should().Be(DateTimeKind.Utc);
		t.UpdatedAt.Should().BeOnOrAfter(before);
	}

	[Fact] // TASK-LIFE-12
	public void SetDueAt_KeepsTheKindTogetherWithTheValue()
	{
		var day = new DateTime(2026, 10, 5);
		var t = new TaskItem("T", Guid.NewGuid(), dueAt: day);
		t.DueAtIsDateOnly.Should().BeFalse();

		t.SetDueAt(day, isDateOnly: true);
		t.DueAtIsDateOnly.Should().BeTrue();
		t.SetDueAt(day);
		t.DueAtIsDateOnly.Should().BeFalse();

		t.SetDueAt(day, isDateOnly: true);
		var invalid = () => t.SetDueAt(day.AddHours(8), isDateOnly: true);
		invalid.Should().Throw<ArgumentException>();
		t.DueAt.Should().Be(day);
		t.DueAtIsDateOnly.Should().BeTrue();

		t.SetDueAt(null, isDateOnly: true);
		t.DueAt.Should().BeNull();
		t.DueAtIsDateOnly.Should().BeFalse();
	}

	[Fact] // TASK-LIFE-05
	public void SetDueAt_Null_ClearsDueDate()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("Title", listId, dueAt: DateTime.UtcNow);

		t.SetDueAt(null);

		t.DueAt.Should().BeNull();
	}

	[Fact]
	public void SetFocusAt_ValidDate_UpdatesFocusAtAndUpdatedAt()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("Title", listId);
		var before = t.UpdatedAt;
		var focusDate = new DateTime(2025, 1, 1, 8, 0, 0, DateTimeKind.Utc);
		t.SetFocusAt(focusDate);
		t.FocusAt.Should().Be(focusDate);
		t.UpdatedAt.Should().BeOnOrAfter(before);
	}

	[Fact]
	public void SetFocusAt_Null_ClearsFocusAt()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("Title", listId);
		t.SetFocusAt(DateTime.UtcNow);
		t.FocusAt.Should().NotBeNull();
		t.ClearFocusAt();
		t.FocusAt.Should().BeNull();
	}

	[Fact]
	public void SetFocusAt_NormalizesToUtc()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("Title", listId);
		var local = new DateTime(2025, 1, 1, 8, 0, 0, DateTimeKind.Local);
		t.SetFocusAt(local);
		t.FocusAt.Should().NotBeNull();
		t.FocusAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
	}

	[Fact]
	public void SetFocusAt_MultipleUpdates_UpdatesValueAndUpdatedAt()
	{
		var listId = Guid.NewGuid();
		var t = new TaskItem("Title", listId);
		var first = new DateTime(2025, 1, 1, 8, 0, 0, DateTimeKind.Utc);
		t.SetFocusAt(first);
		var before = t.UpdatedAt;
		var second = new DateTime(2025, 1, 2, 8, 0, 0, DateTimeKind.Utc);
		t.SetFocusAt(second);
		t.FocusAt.Should().Be(second);
		t.UpdatedAt.Should().BeOnOrAfter(before);
	}

	[Fact] // TASK-COLOR-01
	public void Classification_DefaultsToUndecidedAndExplicitRefusalIsReversibleWithoutAGoal()
	{
		var task = new TaskItem("Renew domain", Guid.NewGuid());
		task.Classification.Should().Be(TaskClassification.Undecided);
		task.ClassificationAtCompletion.Should().BeNull();

		task.SetClassification(TaskClassification.Excluded);
		task.Classification.Should().Be(TaskClassification.Excluded);

		task.SetClassification(TaskClassification.Undecided);
		task.Classification.Should().Be(TaskClassification.Undecided);
		task.GoalId.Should().BeNull();
	}

	[Theory] // TASK-COLOR-01, TASK-COLOR-12
	[InlineData(TaskClassification.Undecided, 0, "Undecided")]
	[InlineData(TaskClassification.Green, 1, "Green")]
	[InlineData(TaskClassification.Red, 2, "Red")]
	[InlineData(TaskClassification.Excluded, 3, "Excluded")]
	public void Classification_StoredValuesAndContractNamesAreStable(TaskClassification value, int stored, string name)
	{
		((int)value).Should().Be(stored);
		value.ToContractName().Should().Be(name);
		TaskClassificationNames.TryParse(name, out var parsed).Should().BeTrue();
		parsed.Should().Be(value);
	}

	[Theory] // TASK-COLOR-12
	[InlineData("Blue")]
	[InlineData("1")]
	[InlineData("green")]
	[InlineData("Green, Red")]
	[InlineData("")]
	[InlineData(null)]
	public void Classification_RejectsNamesOutsideTheContract(string? name)
		=> TaskClassificationNames.TryParse(name, out _).Should().BeFalse();

	[Fact] // TASK-COLOR-03
	public void SetClassification_ChangesNothingElseIncludingUpdatedAt()
	{
		var task = new TaskItem("Title", Guid.NewGuid(), "Details", DateTime.UtcNow, true, Guid.NewGuid());
		task.SetFocusAt(DateTime.UtcNow);
		var expected = new { task.Title, task.Description, task.TaskListId, task.ActiveTaskListId, task.GoalId, task.IsImportant,
			task.DueAt, task.FocusAt, task.IsCompleted, task.CompletedAt, task.CreatedAt, task.UpdatedAt };

		task.SetClassification(TaskClassification.Red);

		task.Classification.Should().Be(TaskClassification.Red);
		task.Should().BeEquivalentTo(expected);
	}

	[Fact] // TASK-COLOR-03
	public void OtherEdits_KeepClassification()
	{
		var task = new TaskItem("Title", Guid.NewGuid(), goalId: Guid.NewGuid());
		task.SetClassification(TaskClassification.Excluded);

		task.SetTitle("Renamed"); task.SetDescription("Details"); task.SetImportant(true);
		task.SetDueAt(DateTime.UtcNow); task.SetFocusAt(DateTime.UtcNow);
		task.AssignToList(Guid.NewGuid()); task.SetGoalId(null);
		task.Complete(); task.Reopen(); task.Trash(); task.Restore();

		task.Classification.Should().Be(TaskClassification.Excluded);
	}

	[Fact] // TASK-COLOR-12
	public void SetClassification_RejectsUndefinedValuesAndTrashedTasksWithoutChangingAnything()
	{
		var task = new TaskItem("Title", Guid.NewGuid());
		task.SetClassification(TaskClassification.Green);
		task.Complete();
		Action undefined = () => task.SetClassification((TaskClassification)4);
		undefined.Should().Throw<ArgumentOutOfRangeException>();

		task.Trash();
		Action trashed = () => task.SetClassification(TaskClassification.Red);
		trashed.Should().Throw<InvalidOperationException>();

		task.Restore();
		task.Classification.Should().Be(TaskClassification.Green);
		task.ClassificationAtCompletion.Should().Be(TaskClassification.Green);
	}

	[Fact] // TASK-COLOR-09
	public void CompletionSnapshot_SurvivesLaterEditsAndRepeatedCompletion()
	{
		var goalA = Guid.NewGuid(); var goalB = Guid.NewGuid();
		var task = new TaskItem("Title", Guid.NewGuid(), goalId: goalA);
		task.SetClassification(TaskClassification.Green);
		task.Complete();
		var completedAt = task.CompletedAt;

		task.SetClassification(TaskClassification.Red); task.SetGoalId(goalB);
		task.Complete();

		task.Classification.Should().Be(TaskClassification.Red); task.GoalId.Should().Be(goalB);
		task.ClassificationAtCompletion.Should().Be(TaskClassification.Green);
		task.GoalIdAtCompletion.Should().Be(goalA);
		task.CompletedAt.Should().Be(completedAt);
	}

	[Theory] // TASK-COLOR-09
	[InlineData(TaskClassification.Undecided)]
	[InlineData(TaskClassification.Excluded)]
	public void CompletionSnapshot_RecordsTheAbsenceOfAGoal(TaskClassification classification)
	{
		var task = new TaskItem("Title", Guid.NewGuid());
		task.SetClassification(classification);
		task.Complete();
		task.SetGoalId(Guid.NewGuid());

		task.ClassificationAtCompletion.Should().Be(classification);
		task.GoalIdAtCompletion.Should().BeNull();
	}

	[Fact] // TASK-COLOR-09
	public void Reopen_ClearsTheSnapshotAndTheNextCompletionRecordsCurrentValues()
	{
		var goalA = Guid.NewGuid(); var goalB = Guid.NewGuid();
		var task = new TaskItem("Title", Guid.NewGuid(), goalId: goalA);
		task.SetClassification(TaskClassification.Green);
		task.Complete();

		task.Reopen();
		task.CompletedAt.Should().BeNull();
		task.ClassificationAtCompletion.Should().BeNull(); task.GoalIdAtCompletion.Should().BeNull();
		task.Classification.Should().Be(TaskClassification.Green); task.GoalId.Should().Be(goalA);

		task.SetClassification(TaskClassification.Red); task.SetGoalId(goalB);
		task.Complete();
		task.ClassificationAtCompletion.Should().Be(TaskClassification.Red);
		task.GoalIdAtCompletion.Should().Be(goalB);
	}
}
