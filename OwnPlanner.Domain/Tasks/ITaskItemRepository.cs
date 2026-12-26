namespace OwnPlanner.Domain.Tasks;

public enum TaskRestoreResult
{
	Restored,
	TaskNotFound,
	OriginalTaskListNotFound
}

public enum TaskPermanentDeleteResult
{
	Deleted,
	TaskNotFound,
	TaskNotTrashed
}

public interface ITaskItemRepository
{
	Task<TaskItem?> GetAsync(Guid id, CancellationToken ct = default);
	/// <summary>Gets one trashed task by id, excluding active tasks.</summary>
	Task<TaskItem?> GetTrashedAsync(Guid id, CancellationToken ct = default);
	Task<IReadOnlyList<TaskItem>> ListAsync(bool includeCompleted, CancellationToken ct = default);
	Task<IReadOnlyList<TaskItem>> ListByTaskListAsync(Guid taskListId, bool includeCompleted, CancellationToken ct = default);
	Task<IReadOnlyList<TaskItem>> ListByFocusDateAsync(DateTime focusDateUtc, bool includeCompleted, CancellationToken ct = default);
	Task<IReadOnlyList<TaskItem>> ListByGoalAsync(Guid goalId, bool includeCompleted, CancellationToken ct = default);

	/// <summary>
	/// Returns a single page of tasks plus the total matching count, ordered deterministically:
	/// planned focus date ascending with unscheduled tasks last, then most-recently-updated, then id
	/// as a total-order tiebreaker so offset paging never skips or repeats rows.
	/// </summary>
	Task<(IReadOnlyList<TaskItem> Items, int TotalCount)> ListPagedAsync(bool includeCompleted, bool onlyImportant, int offset, int limit, CancellationToken ct = default);

	/// <summary>
	/// Returns a single page of tasks belonging to <paramref name="taskListId"/> plus the total
	/// matching count, using the same deterministic ordering as <see cref="ListPagedAsync"/>.
	/// </summary>
	Task<(IReadOnlyList<TaskItem> Items, int TotalCount)> ListByTaskListPagedAsync(Guid taskListId, bool includeCompleted, bool onlyImportant, int offset, int limit, CancellationToken ct = default);

	/// <summary>
	/// Returns a single page of tasks planned for <paramref name="focusDateUtc"/> plus the total
	/// matching count, using the same deterministic ordering as <see cref="ListPagedAsync"/>.
	/// </summary>
	Task<(IReadOnlyList<TaskItem> Items, int TotalCount)> ListByFocusDatePagedAsync(DateTime focusDateUtc, bool includeCompleted, int offset, int limit, CancellationToken ct = default);

	/// <summary>
	/// Returns a single page of tasks linked to <paramref name="goalId"/> plus the total matching
	/// count, using the same deterministic ordering as <see cref="ListPagedAsync"/>.
	/// </summary>
	Task<(IReadOnlyList<TaskItem> Items, int TotalCount)> ListByGoalPagedAsync(Guid goalId, bool includeCompleted, int offset, int limit, CancellationToken ct = default);

	/// <summary>Returns trashed tasks ordered by most recently trashed, then id.</summary>
	Task<(IReadOnlyList<TaskItem> Items, int TotalCount)> ListTrashedPagedAsync(int offset, int limit, CancellationToken ct = default);

	Task AddAsync(TaskItem task, CancellationToken ct = default);
	/// <summary>Applies a change to the current row and saves only the fields it modified, in one write transaction.</summary>
	/// <remarks>The read and the save are serialized against other planner writers, so a concurrent edit of another
	/// field or a recorded completion snapshot is never overwritten with stale values. An exception from
	/// <paramref name="change"/> saves nothing. The callback must be synchronous and free of side effects outside the task.</remarks>
	/// <returns>The saved task, or null when it does not exist or is in Trash and <paramref name="includeTrashed"/> is false.</returns>
	Task<TaskItem?> MutateAsync(Guid id, Action<TaskItem> change, bool includeTrashed = false, CancellationToken ct = default);
	/// <summary>Atomically links an untrashed, unlinked task in an available list to an Active goal.</summary>
	/// <remarks>Checks eligibility and changes only GoalId/UpdatedAt within one write transaction.
	/// An identical active link is idempotent; a conflicting association is never overwritten.
	/// The successful task snapshot is read in the same transaction. All IDs are current-tenant IDs.</remarks>
	Task<TaskGoalLinkResult> LinkToActiveGoalAsync(Guid taskId, Guid goalId, CancellationToken ct = default);
	/// <summary>Atomically restores a trashed task when its original task list still exists.</summary>
	Task<TaskRestoreResult> RestoreAsync(Guid id, CancellationToken ct = default);
	/// <summary>Atomically removes a task only while it remains in Trash.</summary>
	Task<TaskPermanentDeleteResult> PermanentlyDeleteAsync(Guid id, CancellationToken ct = default);
}
