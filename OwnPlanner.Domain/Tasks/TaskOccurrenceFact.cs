namespace OwnPlanner.Domain.Tasks;

/// <summary>Original series ID and scheduled date, including facts preserved outside shortened bounds.</summary>
public sealed record TaskOccurrenceId
{
	public Guid TaskId { get; }
	public DateOnly OccurrenceDate { get; }

	public TaskOccurrenceId(Guid taskId, DateOnly occurrenceDate)
	{
		if (taskId == Guid.Empty) throw new ArgumentException("Task ID is required.", nameof(taskId));
		TaskId = taskId;
		OccurrenceDate = occurrenceDate;
	}
}

public enum TaskOccurrenceStatus
{
	Completed,
	Skipped,
	Cancelled
}

/// <summary>Recorded occurrence outcome. Pending occurrences are calculated and have no fact.</summary>
public sealed record TaskOccurrenceFact
{
	public TaskOccurrenceId Id { get; }
	public TaskOccurrenceStatus Status { get; }
	public DateTime? CompletedAt { get; }
	/// <summary>Series classification when the completion was recorded; null if it predates snapshots.</summary>
	public TaskClassification? ClassificationAtCompletion { get; }
	/// <summary>Series goal when the completion was recorded; null means no goal only when the classification is present.</summary>
	public Guid? GoalIdAtCompletion { get; }

	public TaskOccurrenceFact(TaskOccurrenceId id, TaskOccurrenceStatus status, DateTime? completedAt = null,
		TaskClassification? classificationAtCompletion = null, Guid? goalIdAtCompletion = null)
	{
		ArgumentNullException.ThrowIfNull(id);
		if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
		if ((status == TaskOccurrenceStatus.Completed) != completedAt.HasValue)
			throw new ArgumentException("Only completed facts require a completion instant.", nameof(completedAt));
		if (completedAt.HasValue && completedAt.Value.Kind != DateTimeKind.Utc)
			throw new ArgumentException("Completion instant must be UTC.", nameof(completedAt));
		if (classificationAtCompletion is { } classification && !Enum.IsDefined(classification))
			throw new ArgumentOutOfRangeException(nameof(classificationAtCompletion));
		if (classificationAtCompletion.HasValue && status != TaskOccurrenceStatus.Completed)
			throw new ArgumentException("Only completed facts can have a completion snapshot.", nameof(classificationAtCompletion));
		if (goalIdAtCompletion.HasValue && !classificationAtCompletion.HasValue)
			throw new ArgumentException("A snapshot goal requires a snapshot classification.", nameof(goalIdAtCompletion));
		Id = id;
		Status = status;
		CompletedAt = completedAt;
		ClassificationAtCompletion = classificationAtCompletion;
		GoalIdAtCompletion = goalIdAtCompletion;
	}
}
