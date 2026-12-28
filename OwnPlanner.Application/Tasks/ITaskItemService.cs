using OwnPlanner.Application.Common;
using OwnPlanner.Domain.Tasks;

namespace OwnPlanner.Application.Tasks;

public interface ITaskItemService
{
	/// <summary>Creates a task. An omitted classification stays Undecided; it is never inferred from other fields.</summary>
	/// <remarks>A missing or archived list throws <see cref="KeyNotFoundException"/>, and nothing is saved.
	/// dueAtIsDateOnly marks a deadline given without a time; dueAt must then be midnight UTC of that date.</remarks>
	Task<TaskItemDto> CreateAsync(string title, Guid taskListId, string? description = null, DateTime? dueAt = null, bool isImportant = false, Guid? goalId = null, CancellationToken ct = default, TaskClassification classification = TaskClassification.Undecided, bool dueAtIsDateOnly = false);
	Task<TaskItemDto?> GetAsync(Guid id, CancellationToken ct = default);
	Task<IReadOnlyList<TaskItemDto>> ListAsync(bool includeCompleted = true, CancellationToken ct = default);
	Task<IReadOnlyList<TaskItemDto>> ListByTaskListAsync(Guid taskListId, bool includeCompleted = true, CancellationToken ct = default);
	Task<IReadOnlyList<TaskItemDto>> ListByGoalAsync(Guid goalId, bool includeCompleted = true, CancellationToken ct = default);
	/// <summary>Updates supplied fields; omitted or null values leave existing values unchanged.</summary>
	/// <remarks>clearDueAt clears the deadline even when dueAt is supplied; focus date is unaffected.
	/// clearGoalId similarly takes precedence over goalId. clearDueAt follows ct to preserve positional callers.
	/// dueAtIsDateOnly describes a supplied dueAt as in CreateAsync, and is ignored when dueAt is omitted or cleared.</remarks>
	Task<TaskItemDto> UpdateAsync(Guid id, string? title = null, string? description = null, DateTime? dueAt = null, bool? isImportant = null, Guid? goalId = null, bool clearGoalId = false, CancellationToken ct = default, bool clearDueAt = false, bool dueAtIsDateOnly = false);
	/// <summary>Records the user's explicit classification of a task or a whole series, idempotently.</summary>
	/// <remarks>Changes nothing else, including UpdatedAt and completion snapshots, and is allowed in an archived
	/// list. A missing or trashed task throws <see cref="KeyNotFoundException"/>.</remarks>
	Task<TaskItemDto> SetClassificationAsync(Guid id, TaskClassification classification, CancellationToken ct = default);
	Task AssignToListAsync(Guid taskId, Guid taskListId, CancellationToken ct = default);
	/// <summary>Completes an ordinary task; a recurring task ends its whole series administratively.</summary>
	Task CompleteAsync(Guid id, CancellationToken ct = default);
	/// <summary>Reopens an ordinary task. Recurring tasks require explicit successor-based resumption.</summary>
	Task ReopenAsync(Guid id, CancellationToken ct = default);
	/// <summary>Moves a task to Trash idempotently. A recurring series catches up and ends, preserving history.</summary>
	Task DeleteAsync(Guid id, CancellationToken ct = default);
	/// <summary>Lists tasks currently in Trash.</summary>
	Task<PagedResult<TrashedTaskItemDto>> ListTrashedPagedAsync(int offset, int limit, CancellationToken ct = default);
	/// <summary>Restores a trashed task to its original task list when that list still exists. Recurring series remain ended with history intact; resumption requires a new successor.</summary>
	Task RestoreAsync(Guid id, CancellationToken ct = default);
	/// <summary>Permanently deletes a task, but only after it has already been moved to Trash.</summary>
	Task PermanentlyDeleteAsync(Guid id, CancellationToken ct = default);

	Task SetFocusDateAsync(Guid id, DateTime? focusDateUtc, CancellationToken ct = default);
	Task ClearFocusDateAsync(Guid id, CancellationToken ct = default);
	Task<IReadOnlyList<TaskItemDto>> ListByFocusDateAsync(DateTime focusDateUtc, bool includeCompleted = false, CancellationToken ct = default);

	/// <summary>
	/// Paged list operations. <c>limit</c> is clamped to [1, 100] (0 or negative falls back to the
	/// default page size); <c>offset</c> is floored at 0. Results use the repository's deterministic
	/// ordering so offset paging is stable.
	/// </summary>
	Task<PagedResult<TaskItemDto>> ListPagedAsync(bool includeCompleted, bool onlyImportant, int offset, int limit, CancellationToken ct = default);
	Task<PagedResult<TaskItemDto>> ListByTaskListPagedAsync(Guid taskListId, bool includeCompleted, bool onlyImportant, int offset, int limit, CancellationToken ct = default);
	Task<PagedResult<TaskItemDto>> ListByGoalPagedAsync(Guid goalId, bool includeCompleted, int offset, int limit, CancellationToken ct = default);
	Task<PagedResult<TaskItemDto>> ListByFocusDatePagedAsync(DateTime focusDateUtc, bool includeCompleted, int offset, int limit, CancellationToken ct = default);
}
