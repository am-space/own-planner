namespace OwnPlanner.Application.WeeklyReviews;

/// <summary>Application snapshot of local calendar preferences. Enabling requires an explicit timezone.</summary>
public sealed class WeeklyReviewPreferences
{
	public int Id { get; set; } = 1;
	public bool Enabled { get; set; }
	public string? TimeZoneId { get; set; }
	/// <summary>
	/// IANA name of <see cref="TimeZoneId"/> for browsers, which reject Windows names. Computed and never stored.
	/// Null when no timezone is selected or no IANA name is known.
	/// </summary>
	public string? IanaTimeZoneId => WeeklyReviewCalendar.ToIanaId(TimeZoneId);
	public int WeekStart { get; set; } = 1;
	public string ReminderTime { get; set; } = "18:00";
	public string Channel { get; set; } = "telegram";
	public DateOnly? PausedGoalsMentionMonth { get; set; }
}

/// <summary>Application snapshot of a shared review and its delivery occurrence. Persistence mapping belongs to Infrastructure.</summary>
public sealed class WeeklyReviewState
{
	public Guid Id { get; set; } = Guid.NewGuid();
	public DateOnly TargetWeek { get; set; }
	public string TimeZoneId { get; set; } = "UTC";
	public DateTime StartsAtUtc { get; set; }
	public DateTime EndsAtUtc { get; set; }
	public DateTime ScheduledAtUtc { get; set; }
	public string Status { get; set; } = "notStarted";
	public DateTime? DeferredUntilUtc { get; set; }
	public int Occurrence { get; set; }
	public string Delivery { get; set; } = "pending";
	public int Attempts { get; set; }
	public DateTime? RetryAtUtc { get; set; }
	public bool OfferedInChat { get; set; }
	public bool GoalCreationOfferedInChat { get; set; }
	/// <summary>The first presented page has checked the active-goal limit, whether or not a warning was needed.</summary>
	public bool ActiveGoalLimitWarned { get; set; }
}
