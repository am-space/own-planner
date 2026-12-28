using System.Text.Json.Serialization;
using OwnPlanner.Domain.Tasks;

namespace OwnPlanner.Application.Tasks;

public record TaskItemDto(
	Guid Id,
	string Title,
	string? Description,
	bool IsCompleted,
	bool IsImportant,
	DateTime CreatedAt,
	DateTime UpdatedAt,
	DateTime? DueAt,
	DateTime? CompletedAt,
	Guid TaskListId,
	DateTime? FocusAt, // My Day feature
	Guid? GoalId
)
{
	public bool IsRecurring { get; init; }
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
