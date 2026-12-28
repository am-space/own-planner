using OwnPlanner.Application.Common;
using OwnPlanner.Domain.Contexts;
using OwnPlanner.Domain.Goals;
using OwnPlanner.Domain.Tasks;
using System.Text.Json.Serialization;

namespace OwnPlanner.Application.Planner;

public static class PlannerReadDefaults
{
	public const int DefaultPageSize = 25;
	public const int MaximumPageSize = 100;
	public const int PreviewLength = 240;
}

public enum PlannerTaskStatus
{
	Open,
	Completed,
	All
}

public enum PlannerGoalStatus
{
	Active,
	Achieved,
	Dropped,
	All,
	Paused
}

public sealed record PlannerTaskQuery(
	string? Search = null,
	PlannerTaskStatus Status = PlannerTaskStatus.Open,
	bool ImportantOnly = false,
	Guid? TaskListId = null,
	Guid? ContextId = null,
	Guid? GoalId = null,
	int Offset = 0,
	int Limit = PlannerReadDefaults.DefaultPageSize,
	TaskClassification? Classification = null);

public sealed record PlannerGoalQuery(
	string? Search = null,
	PlannerGoalStatus Status = PlannerGoalStatus.Active,
	GoalHorizon? Horizon = null,
	int Offset = 0,
	int Limit = PlannerReadDefaults.DefaultPageSize);

public sealed record PlannerNoteQuery(
	string? Search = null,
	bool PinnedOnly = false,
	Guid? NoteListId = null,
	Guid? ContextId = null,
	Guid? GoalId = null,
	int Offset = 0,
	int Limit = PlannerReadDefaults.DefaultPageSize);

public sealed record PlannerTaskSummaryDto(
	Guid Id,
	string Title,
	string? DescriptionPreview,
	bool IsCompleted,
	bool IsImportant,
	DateTime? DueAt,
	DateTime? FocusAt,
	DateTime UpdatedAt,
	Guid TaskListId,
	string TaskListName,
	Guid? ContextId,
	string? ContextName,
	Guid? GoalId,
	string? GoalName)
{
	/// <summary>Optional series metadata; ordinary task rows retain their existing meaning.</summary>
	public PlannerRecurrenceDto? Recurrence { get; init; }
	/// <summary>Current user choice; a series has one value for all its occurrences.</summary>
	[JsonConverter(typeof(JsonStringEnumConverter))]
	public TaskClassification Classification { get; init; }
}

public sealed record PlannerTaskDetailDto(
	Guid Id,
	string Title,
	string? Description,
	bool IsCompleted,
	bool IsImportant,
	DateTime CreatedAt,
	DateTime UpdatedAt,
	DateTime? DueAt,
	DateTime? CompletedAt,
	DateTime? FocusAt,
	Guid TaskListId,
	string TaskListName,
	Guid? ContextId,
	string? ContextName,
	Guid? GoalId,
	string? GoalName)
{
	/// <summary>Optional series metadata; ordinary task rows retain their existing meaning.</summary>
	public PlannerRecurrenceDto? Recurrence { get; init; }
	/// <summary>True when the deadline is a calendar date without a time; DueAt is then midnight UTC of that date.</summary>
	public bool DueAtIsDateOnly { get; init; }
	/// <summary>Current user choice; a series has one value for all its occurrences.</summary>
	[JsonConverter(typeof(JsonStringEnumConverter))]
	public TaskClassification Classification { get; init; }
	/// <summary>Value recorded with an ordinary completion. Null on a completed task means no snapshot exists.</summary>
	[JsonConverter(typeof(JsonStringEnumConverter))]
	public TaskClassification? ClassificationAtCompletion { get; init; }
	/// <summary>Goal recorded with the completion; null means no goal only when the classification snapshot is present.</summary>
	public Guid? GoalIdAtCompletion { get; init; }
}

public sealed record PlannerGoalSummaryDto(
	Guid Id,
	string Title,
	string? DescriptionPreview,
	[property: JsonConverter(typeof(JsonStringEnumConverter))] GoalHorizon Horizon,
	string? TargetPeriod,
	DateTime? TargetDate,
	[property: JsonConverter(typeof(JsonStringEnumConverter))] GoalStatus Status,
	string? Metric,
	string? MetricCurrent,
	DateTime UpdatedAt);

public sealed record PlannerGoalDetailDto(
	Guid Id,
	string Title,
	string? Description,
	[property: JsonConverter(typeof(JsonStringEnumConverter))] GoalHorizon Horizon,
	string? TargetPeriod,
	DateTime? TargetDate,
	[property: JsonConverter(typeof(JsonStringEnumConverter))] GoalStatus Status,
	string? Metric,
	string? MetricCurrent,
	DateTime CreatedAt,
	DateTime UpdatedAt);

public sealed record PlannerNoteSummaryDto(
	Guid Id,
	string Title,
	string? ContentPreview,
	bool IsPinned,
	DateTime UpdatedAt,
	Guid NoteListId,
	string NoteListName,
	Guid? ContextId,
	string? ContextName,
	Guid? GoalId,
	string? GoalName);

public sealed record PlannerNoteDetailDto(
	Guid Id,
	string Title,
	string? Content,
	bool IsPinned,
	DateTime CreatedAt,
	DateTime UpdatedAt,
	Guid NoteListId,
	string NoteListName,
	Guid? ContextId,
	string? ContextName,
	Guid? GoalId,
	string? GoalName);

public sealed record PlannerListOptionDto(
	Guid Id,
	string Name,
	string? Color,
	bool IsArchived);

public sealed record PlannerContextOptionDto(
	Guid Id,
	string Name,
	string? Color,
	[property: JsonConverter(typeof(JsonStringEnumConverter))] ContextStatus Status);

public sealed record PlannerGoalOptionDto(
	Guid Id,
	string Name,
	[property: JsonConverter(typeof(JsonStringEnumConverter))] GoalStatus Status);

public sealed record PlannerFilterOptionsDto(
	IReadOnlyList<PlannerListOptionDto> TaskLists,
	IReadOnlyList<PlannerListOptionDto> NoteLists,
	IReadOnlyList<PlannerContextOptionDto> Contexts,
	IReadOnlyList<PlannerGoalOptionDto> Goals);


/// <summary>One persisted series, never an expanded occurrence list. Outstanding flags concern
/// open shortened series only; recorded facts and effective expiry decide whether work remains.
/// Links identify original series in this tenant and do not transfer work or completion.</summary>
public sealed record PlannerRecurrenceDto(string Summary, DateOnly StartDate, DateOnly? EndDate,
	string MissedPolicy, Guid? PredecessorTaskId, Guid? SuccessorTaskId,
	bool HasOutstandingWork, bool PreviousSeriesHasOutstandingWork);
