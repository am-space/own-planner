using FluentAssertions;
using NSubstitute;
using OwnPlanner.Application.Tasks;
using OwnPlanner.Domain.Tasks;

namespace OwnPlanner.Application.Tests.Tasks;

public class TaskItemServiceTests
{
	private readonly ITaskItemRepository _repo = Substitute.For<ITaskItemRepository>();
	private readonly ITaskListRepository _taskListRepo = Substitute.For<ITaskListRepository>();
	private readonly ITaskItemService _svc;

	public TaskItemServiceTests()
	{
		_svc = new TaskItemService(_repo, _taskListRepo);
		// The repository applies the change to the row it reads itself; the lookup stubs supply that row.
		_repo.MutateAsync(Arg.Any<Guid>(), Arg.Any<Action<TaskItem>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(async call =>
		{
			var (id, change, includeTrashed, ct) = (call.ArgAt<Guid>(0), call.ArgAt<Action<TaskItem>>(1), call.ArgAt<bool>(2), call.ArgAt<CancellationToken>(3));
			var item = await _repo.GetAsync(id, ct) ?? (includeTrashed ? await _repo.GetTrashedAsync(id, ct) : null);
			if (item is not null) change(item);
			return item;
		});
	}

	private Task ReceivedMutation(int count, CancellationToken ct) =>
		_repo.Received(count).MutateAsync(Arg.Any<Guid>(), Arg.Any<Action<TaskItem>>(), Arg.Any<bool>(), ct);

	[Theory] // TASK-COLOR-02
	[InlineData(null)]
	[InlineData(TaskClassification.Green)]
	[InlineData(TaskClassification.Excluded)]
	public async Task CreateAsync_KeepsOnlyAnExplicitClassificationAndNeedsNoGoal(TaskClassification? selected)
	{
		var ct = TestContext.Current.CancellationToken;
		var list = new TaskList("List");
		_taskListRepo.GetAsync(list.Id, ct).Returns(list);

		var dto = selected is { } value
			? await _svc.CreateAsync("Protect our savings", list.Id, ct: ct, classification: value)
			: await _svc.CreateAsync("Protect our savings", list.Id, null, null, false, null, ct);

		dto.Classification.Should().Be(selected ?? TaskClassification.Undecided);
		dto.GoalId.Should().BeNull();
		await _repo.Received(1).AddAsync(Arg.Is<TaskItem>(t => t != null && t.Classification == dto.Classification), ct);
	}

	[Fact] // TASK-COLOR-03, TASK-COLOR-09
	public async Task SetClassificationAsync_ChangesOnlyTheCurrentChoiceEvenAfterCompletion()
	{
		var ct = TestContext.Current.CancellationToken;
		var item = new TaskItem("Title", Guid.NewGuid(), "Description", isImportant: true, goalId: Guid.NewGuid());
		item.SetClassification(TaskClassification.Green);
		item.Complete();
		_repo.GetAsync(item.Id, ct).Returns(item);
		var before = await _svc.GetAsync(item.Id, ct);

		var result = await _svc.SetClassificationAsync(item.Id, TaskClassification.Red, ct);
		(await _svc.SetClassificationAsync(item.Id, TaskClassification.Red, ct)).Should().Be(result);

		result.Should().Be(before! with { Classification = TaskClassification.Red });
		result.ClassificationAtCompletion.Should().Be(TaskClassification.Green);
	}

	[Fact] // TASK-COLOR-12
	public async Task SetClassificationAsync_MissingTaskAndUndefinedValueFail()
	{
		var ct = TestContext.Current.CancellationToken;
		var missing = () => _svc.SetClassificationAsync(Guid.NewGuid(), TaskClassification.Red, ct);
		await missing.Should().ThrowAsync<KeyNotFoundException>();
		var item = new TaskItem("Title", Guid.NewGuid());
		_repo.GetAsync(item.Id, ct).Returns(item);
		var undefined = () => _svc.SetClassificationAsync(item.Id, (TaskClassification)9, ct);
		await undefined.Should().ThrowAsync<ArgumentOutOfRangeException>();
		item.Classification.Should().Be(TaskClassification.Undecided);
	}

	[Theory] // TASK-LIFE-04, TASK-LIFE-05
	[InlineData(false, false)]
	[InlineData(false, true)]
	[InlineData(true, false)]
	[InlineData(true, true)]
	public async Task UpdateAsync_ClearDueAt_PreservesUnrelatedFields(bool hasDeadline, bool completed)
	{
		var ct = TestContext.Current.CancellationToken;
		var item = new TaskItem("Title", Guid.NewGuid(), "Description",
			hasDeadline ? new DateTime(2026, 9, 20) : null, true, Guid.NewGuid());
		item.SetFocusAt(new DateTime(2026, 9, 21));
		if (completed) item.Complete();
		_repo.GetAsync(item.Id, ct).Returns(item);
		var before = await _svc.GetAsync(item.Id, ct);

		var result = await _svc.UpdateAsync(item.Id, ct: ct, clearDueAt: true);

		result.DueAt.Should().BeNull();
		result.Should().BeEquivalentTo(before!, options => options.Excluding(x => x.DueAt).Excluding(x => x.UpdatedAt));
		await ReceivedMutation(1, ct);
	}

	[Fact]
	public async Task UpdateAsync_ClearDueAt_TakesPrecedenceAndAllowsOtherUpdates()
	{
		var ct = TestContext.Current.CancellationToken;
		var item = new TaskItem("Old", Guid.NewGuid(), dueAt: new DateTime(2026, 9, 20));
		_repo.GetAsync(item.Id, ct).Returns(item);
		var goal = Guid.NewGuid();

		var result = await _svc.UpdateAsync(item.Id, "New", "Updated", new DateTime(2026, 10, 1), true, goal, false, ct, clearDueAt: true);

		result.DueAt.Should().BeNull();
		result.Title.Should().Be("New");
		result.Description.Should().Be("Updated");
		result.IsImportant.Should().BeTrue();
		result.GoalId.Should().Be(goal);
	}

	[Fact] // TASK-LIFE-05
	public async Task UpdateAsync_NullOrOmittedDatePreservesDeadline_AndPositionalCallerCanReplaceIt()
	{
		var ct = TestContext.Current.CancellationToken;
		var original = new DateTime(2026, 9, 20);
		var item = new TaskItem("Title", Guid.NewGuid(), dueAt: original);
		_repo.GetAsync(item.Id, ct).Returns(item);

		(await _svc.UpdateAsync(item.Id, ct: ct)).DueAt.Should().Be(original);
		(await _svc.UpdateAsync(item.Id, dueAt: null, ct: ct)).DueAt.Should().Be(original);
		(await _svc.UpdateAsync(item.Id, null, null, original.AddDays(1), null, null, false, ct))
			.DueAt.Should().Be(original.AddDays(1));
	}

	[Fact]
	public async Task DeleteAsync_TrashesTaskAndIsIdempotent()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var item = new TaskItem("task", Guid.NewGuid());
		_repo.GetAsync(id, ct).Returns(item, (TaskItem?)null);
		_repo.GetTrashedAsync(id, ct).Returns(item);

		await _svc.DeleteAsync(id, ct);
		var trashedAt = item.TrashedAt;
		await _svc.DeleteAsync(id, ct);

		item.TrashedAt.Should().Be(trashedAt);
		item.ActiveTaskListId.Should().BeNull();
		await ReceivedMutation(2, ct);
	}

	[Fact]
	public async Task RestoreAsync_RestoresToOriginalList()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		_repo.RestoreAsync(id, ct).Returns(TaskRestoreResult.Restored);

		await _svc.RestoreAsync(id, ct);

		await _repo.Received(1).RestoreAsync(id, ct);
	}

	[Fact]
	public async Task RestoreAsync_WhenOriginalListIsMissing_FailsWithoutChangingTask()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		_repo.RestoreAsync(id, ct).Returns(TaskRestoreResult.OriginalTaskListNotFound);

		var act = () => _svc.RestoreAsync(id, ct);

		await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*original task list*");
	}

	[Fact]
	public async Task PermanentlyDeleteAsync_RequiresTrashedTask()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		_repo.PermanentlyDeleteAsync(id, ct).Returns(TaskPermanentDeleteResult.TaskNotTrashed);

		var act = () => _svc.PermanentlyDeleteAsync(id, ct);

		await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already in Trash*");
		await _repo.Received(1).PermanentlyDeleteAsync(id, ct);
	}

	[Fact]
	public async Task PermanentlyDeleteAsync_WhenTaskDoesNotExist_ThrowsKeyNotFound()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		_repo.PermanentlyDeleteAsync(id, ct).Returns(TaskPermanentDeleteResult.TaskNotFound);

		var act = () => _svc.PermanentlyDeleteAsync(id, ct);

		await act.Should().ThrowAsync<KeyNotFoundException>();
	}

	[Fact]
	public async Task CreateAsync_Adds_And_Maps()
	{
		var ct = TestContext.Current.CancellationToken;
		TaskItem? captured = null;
		var listId = Guid.NewGuid();
		var taskList = new TaskList("Test List");
		_taskListRepo.GetAsync(listId, ct).Returns(taskList);
		_repo.AddAsync(Arg.Do<TaskItem>(x => captured = x), ct)
		.Returns(Task.CompletedTask);

		var dto = await _svc.CreateAsync("title", listId, "desc", ct: ct);

		await _repo.Received(1).AddAsync(Arg.Any<TaskItem>(), ct);
		dto.Title.Should().Be("title");
		dto.Description.Should().Be("desc");
		dto.TaskListId.Should().Be(listId);
		captured.Should().NotBeNull();
		dto.Id.Should().Be(captured!.Id);
	}

	[Fact] // TASK-LIFE-03
	public async Task CreateAsync_ThrowsKeyNotFoundException_WhenTaskListNotFound()
	{
		var ct = TestContext.Current.CancellationToken;
		var listId = Guid.NewGuid();
		_taskListRepo.GetAsync(listId, ct).Returns((TaskList?)null);

		var act = async () => await _svc.CreateAsync("title", listId, "desc", ct: ct);

		await act.Should().ThrowAsync<KeyNotFoundException>()
			.WithMessage($"TaskList {listId} not found");
	}

	[Fact] // TASK-LIFE-11
	public async Task CreateAsync_ArchivedList_IsRejectedWithoutSaving()
	{
		var ct = TestContext.Current.CancellationToken;
		var list = new TaskList("Archived");
		list.Archive();
		_taskListRepo.GetAsync(list.Id, ct).Returns(list);

		var act = () => _svc.CreateAsync("title", list.Id, ct: ct);

		await act.Should().ThrowAsync<KeyNotFoundException>().WithMessage($"TaskList {list.Id} is archived");
		await _repo.DidNotReceiveWithAnyArgs().AddAsync(default!, ct);
	}

	[Fact] // TASK-LIFE-01
	public async Task CompleteAsync_Gets_Updates()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var item = new TaskItem("x", listId);
		_repo.GetAsync(id, ct).Returns(item);

		await _svc.CompleteAsync(id, ct);

		item.IsCompleted.Should().BeTrue();
		await ReceivedMutation(1, ct);
	}

	[Fact]
	public async Task AssignToListAsync_ThrowsKeyNotFoundException_WhenTaskListNotFound()
	{
		var ct = TestContext.Current.CancellationToken;
		var taskId = Guid.NewGuid();
		var oldListId = Guid.NewGuid();
		var newListId = Guid.NewGuid();
		var item = new TaskItem("x", oldListId);
		_repo.GetAsync(taskId, ct).Returns(item);
		_taskListRepo.GetAsync(newListId, ct).Returns((TaskList?)null);

		var act = async () => await _svc.AssignToListAsync(taskId, newListId, ct);

		await act.Should().ThrowAsync<KeyNotFoundException>()
			.WithMessage($"TaskList {newListId} not found");
	}

	[Fact]
	public async Task ListAsync_Maps_Items()
	{
		var ct = TestContext.Current.CancellationToken;
		var listId = Guid.NewGuid();
		var items = new[] { new TaskItem("a", listId), new TaskItem("b", listId) }.ToList();
		_repo.ListAsync(true, ct).Returns(items);

		var list = await _svc.ListAsync(true, ct);

		list.Should().HaveCount(2);
		list.Select(x => x.Title).Should().Contain(["a", "b"]);
	}

	[Fact]
	public async Task UpdateAsync_UpdatesTitle()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var item = new TaskItem("Old Title", listId);
		_repo.GetAsync(id, ct).Returns(item);

		var dto = await _svc.UpdateAsync(id, title: "New Title", ct: ct);

		dto.Title.Should().Be("New Title");
		await ReceivedMutation(1, ct);
	}

	[Fact]
	public async Task UpdateAsync_UpdatesDescription()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var item = new TaskItem("Title", listId, "Old Description");
		_repo.GetAsync(id, ct).Returns(item);

		var dto = await _svc.UpdateAsync(id, description: "New Description", ct: ct);

		dto.Description.Should().Be("New Description");
		await ReceivedMutation(1, ct);
	}

	[Fact]
	public async Task UpdateAsync_UpdatesDueAt()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var item = new TaskItem("Title", listId);
		var dueDate = new DateTime(2024, 12, 31);
		_repo.GetAsync(id, ct).Returns(item);

		var dto = await _svc.UpdateAsync(id, dueAt: dueDate, ct: ct);

		dto.DueAt.Should().NotBeNull();
		dto.DueAt!.Value.Year.Should().Be(2024);
		dto.DueAt.Value.Month.Should().Be(12);
		dto.DueAt.Value.Day.Should().Be(31);
		await ReceivedMutation(1, ct);
	}

	[Fact]
	public async Task UpdateAsync_UpdatesMultipleFields()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var item = new TaskItem("Old Title", listId, "Old Description");
		var dueDate = new DateTime(2024, 12, 31);
		_repo.GetAsync(id, ct).Returns(item);

		var dto = await _svc.UpdateAsync(id, "New Title", "New Description", dueDate, ct: ct);

		dto.Title.Should().Be("New Title");
		dto.Description.Should().Be("New Description");
		dto.DueAt.Should().NotBeNull();
		await ReceivedMutation(1, ct);
	}

	[Fact] // TASK-LIFE-04
	public async Task UpdateAsync_OnlyUpdatesProvidedFields()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var item = new TaskItem("Original Title", listId, "Original Description");
		_repo.GetAsync(id, ct).Returns(item);

		var dto = await _svc.UpdateAsync(id, title: "New Title", ct: ct);

		dto.Title.Should().Be("New Title");
		dto.Description.Should().Be("Original Description");
		await ReceivedMutation(1, ct);
	}

	[Fact]
	public async Task UpdateAsync_ThrowsKeyNotFoundException_WhenTaskNotFound()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		_repo.GetAsync(id, ct).Returns((TaskItem?)null);

		var act = async () => await _svc.UpdateAsync(id, title: "New Title", ct: ct);

		await act.Should().ThrowAsync<KeyNotFoundException>()
			.WithMessage($"Task {id} not found");
	}

	[Fact]
	public async Task CreateAsync_Adds_And_Maps_IsImportant()
	{
		var ct = TestContext.Current.CancellationToken;
		TaskItem? captured = null;
		var listId = Guid.NewGuid();
		var taskList = new TaskList("Test List");
		_taskListRepo.GetAsync(listId, ct).Returns(taskList);
		_repo.AddAsync(Arg.Do<TaskItem>(x => captured = x), ct)
		.Returns(Task.CompletedTask);

		var dto = await _svc.CreateAsync("title", listId, "desc", isImportant: true, ct: ct);

		dto.IsImportant.Should().BeTrue();
		captured.Should().NotBeNull();
		captured!.IsImportant.Should().BeTrue();
	}

	[Fact] // TASK-LIFE-04
	public async Task UpdateAsync_UpdatesIsImportant()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var item = new TaskItem("Title", listId);
		_repo.GetAsync(id, ct).Returns(item);

		var dto = await _svc.UpdateAsync(id, isImportant: true, ct: ct);

		dto.IsImportant.Should().BeTrue();
		item.IsImportant.Should().BeTrue();
		await ReceivedMutation(1, ct);
	}

	[Fact] // TASK-LIFE-07
	public async Task SetFocusDateAsync_SetsFocusAtAndUpdates()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var item = new TaskItem("Title", listId);
		_repo.GetAsync(id, ct).Returns(item);
		var focusDate = new DateTime(2025, 1, 1, 8, 0, 0, DateTimeKind.Utc);

		await _svc.SetFocusDateAsync(id, focusDate, ct);

		item.FocusAt.Should().Be(focusDate);
		await ReceivedMutation(1, ct);
	}

	[Fact] // TASK-LIFE-07
	public async Task ClearFocusDateAsync_ClearsFocusAtAndUpdates()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var item = new TaskItem("Title", listId);
		item.SetFocusAt(DateTime.UtcNow);
		_repo.GetAsync(id, ct).Returns(item);

		await _svc.ClearFocusDateAsync(id, ct);

		item.FocusAt.Should().BeNull();
		await ReceivedMutation(1, ct);
	}

	[Fact]
	public async Task ListByFocusDateAsync_ReturnsTasksWithFocusDate()
	{
		var ct = TestContext.Current.CancellationToken;
		var listId = Guid.NewGuid();
		var focusDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
		var items = new[]
		{
			new TaskItem("a", listId) { },
			new TaskItem("b", listId) { }
		};
		items[0].SetFocusAt(focusDate);
		items[1].SetFocusAt(focusDate.AddDays(1));
		_repo.ListByFocusDateAsync(focusDate, false, ct).Returns([items[0]]);

		var result = await _svc.ListByFocusDateAsync(focusDate, ct: ct);

		result.Should().HaveCount(1);
		result[0].Title.Should().Be("a");
		result[0].FocusAt.Should().Be(focusDate);
	}

	[Fact]
	public async Task Map_IncludesFocusAt()
	{
		var ct = TestContext.Current.CancellationToken;
		var listId = Guid.NewGuid();
		var focusDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
		var item = new TaskItem("Title", listId);
		item.SetFocusAt(focusDate);
		_repo.GetAsync(item.Id, ct).Returns(item);

		var dto = await _svc.GetAsync(item.Id, ct);
		dto!.FocusAt.Should().Be(focusDate);
	}

	[Fact] // TASK-LIFE-02
	public async Task CreateAsync_SetsGoalId_InDto()
	{
		var ct = TestContext.Current.CancellationToken;
		var listId = Guid.NewGuid();
		var goalId = Guid.NewGuid();
		var taskList = new TaskList("Test List");
		_taskListRepo.GetAsync(listId, ct).Returns(taskList);
		_repo.AddAsync(Arg.Any<TaskItem>(), ct).Returns(Task.CompletedTask);

		var dto = await _svc.CreateAsync("title", listId, goalId: goalId, ct: ct);

		dto.GoalId.Should().Be(goalId);
	}

	[Fact]
	public async Task UpdateAsync_SetsGoalId()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var goalId = Guid.NewGuid();
		var item = new TaskItem("Title", listId);
		_repo.GetAsync(id, ct).Returns(item);

		var dto = await _svc.UpdateAsync(id, goalId: goalId, ct: ct);

		item.GoalId.Should().Be(goalId);
		dto.GoalId.Should().Be(goalId);
		await ReceivedMutation(1, ct);
	}

	[Fact]
	public async Task UpdateAsync_ClearsGoalId_WhenClearGoalIdIsTrue()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var goalId = Guid.NewGuid();
		var item = new TaskItem("Title", listId, goalId: goalId);
		_repo.GetAsync(id, ct).Returns(item);

		var dto = await _svc.UpdateAsync(id, clearGoalId: true, ct: ct);

		item.GoalId.Should().BeNull();
		dto.GoalId.Should().BeNull();
		await ReceivedMutation(1, ct);
	}

	[Fact]
	public async Task UpdateAsync_ClearGoalId_TakesPrecedenceOver_GoalId()
	{
		var ct = TestContext.Current.CancellationToken;
		var id = Guid.NewGuid();
		var listId = Guid.NewGuid();
		var newGoalId = Guid.NewGuid();
		var item = new TaskItem("Title", listId, goalId: Guid.NewGuid());
		_repo.GetAsync(id, ct).Returns(item);

		var dto = await _svc.UpdateAsync(id, goalId: newGoalId, clearGoalId: true, ct: ct);

		item.GoalId.Should().BeNull();
		dto.GoalId.Should().BeNull();
		await ReceivedMutation(1, ct);
	}

	[Fact]
	public async Task ListByGoalAsync_DelegatesToRepo_AndMapsResults()
	{
		var ct = TestContext.Current.CancellationToken;
		var listId = Guid.NewGuid();
		var goalId = Guid.NewGuid();
		var items = new[]
		{
			new TaskItem("a", listId, goalId: goalId),
			new TaskItem("b", listId, goalId: goalId)
		}.ToList();
		_repo.ListByGoalAsync(goalId, true, ct).Returns(items);

		var result = await _svc.ListByGoalAsync(goalId, ct: ct);

		result.Should().HaveCount(2);
		result.Should().OnlyContain(x => x.GoalId == goalId);
	}

	[Fact]
	public async Task ListPagedAsync_MapsItems_AndComputesPaging()
	{
		var ct = TestContext.Current.CancellationToken;
		var listId = Guid.NewGuid();
		var items = new[] { new TaskItem("a", listId), new TaskItem("b", listId) }.ToList();
		_repo.ListPagedAsync(false, false, 0, 25, ct).Returns((items, 10));

		var page = await _svc.ListPagedAsync(false, false, 0, 25, ct);

		page.Items.Should().HaveCount(2);
		page.TotalCount.Should().Be(10);
		page.Offset.Should().Be(0);
		page.Limit.Should().Be(25);
		page.HasMore.Should().BeTrue(); // 0 + 2 < 10
	}

	[Fact]
	public async Task ListPagedAsync_HasMoreFalse_WhenPageReachesEnd()
	{
		var ct = TestContext.Current.CancellationToken;
		var listId = Guid.NewGuid();
		var items = new[] { new TaskItem("a", listId), new TaskItem("b", listId) }.ToList();
		_repo.ListPagedAsync(false, false, 8, 25, ct).Returns((items, 10));

		var page = await _svc.ListPagedAsync(false, false, 8, 25, ct);

		page.HasMore.Should().BeFalse(); // 8 + 2 == 10
	}

	[Fact]
	public async Task ListPagedAsync_ClampsLimitToMax()
	{
		var ct = TestContext.Current.CancellationToken;
		_repo.ListPagedAsync(false, false, 0, TaskItemService.MaxPageLimit, ct)
			.Returns(([], 0));

		var page = await _svc.ListPagedAsync(false, false, 0, 5000, ct);

		page.Limit.Should().Be(TaskItemService.MaxPageLimit);
		await _repo.Received(1).ListPagedAsync(false, false, 0, TaskItemService.MaxPageLimit, ct);
	}

	[Fact]
	public async Task ListPagedAsync_NonPositiveLimit_FallsBackToDefault()
	{
		var ct = TestContext.Current.CancellationToken;
		_repo.ListPagedAsync(false, false, 0, TaskItemService.DefaultPageLimit, ct)
			.Returns(([], 0));

		var page = await _svc.ListPagedAsync(false, false, 0, 0, ct);

		page.Limit.Should().Be(TaskItemService.DefaultPageLimit);
	}

	[Fact]
	public async Task ListPagedAsync_FloorsNegativeOffsetToZero()
	{
		var ct = TestContext.Current.CancellationToken;
		_repo.ListPagedAsync(false, false, 0, 25, ct).Returns(([], 0));

		var page = await _svc.ListPagedAsync(false, false, -5, 25, ct);

		page.Offset.Should().Be(0);
		await _repo.Received(1).ListPagedAsync(false, false, 0, 25, ct);
	}
}
