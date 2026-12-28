using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using ModelContextProtocol.Server;
using OwnPlanner.Application.Common;
using OwnPlanner.Application.Calendar;
using OwnPlanner.Application.Tasks;
using OwnPlanner.Domain.Tasks;

namespace OwnPlanner.Mcp.Tools;

[McpServerToolType]
public partial class TaskItemTools
{
	/// <summary>
	/// Maximum number of original <see cref="TaskItemDto.Description"/> characters kept by list tools
	/// before truncation. Full description is available via <c>taskitem_get</c>. Keeps list payloads
	/// small so they don't dominate the model's context.
	/// </summary>
	private const int DescriptionPreviewMaxLength = 200;
	private const string TruncationSuffix = "… [truncated — call taskitem_get for full description]";

	private readonly ITaskItemService _service;
	private readonly IPlanningCalendar _calendar;

	public TaskItemTools(ITaskItemService service, IPlanningCalendar calendar)
	{
		_service = service;
		_calendar = calendar;
	}

	[McpServerTool(Name = "taskitem_create"), Description("Create a task. TaskListId is required and must identify a list that is not archived. dueAt is optional and should be used only for real deadlines (external or fixed commitments). Use a plain date such as 2026-10-05 when the user gave no time; dueAtIsDateOnly in the result confirms it. Optional classification records the user's own explicit choice: Undecided, Green (moves toward a result), Red (keeps what is achieved) or Excluded (user declined to classify). Omit it unless the user stated it; never infer it. Returns task information. [TASK-LIFE-02] [TASK-LIFE-03] [TASK-LIFE-10] [TASK-LIFE-11] [TASK-LIFE-12]")]
	public async Task<object> CreateTask(string title, Guid taskListId, string? description = null, string? dueAt = null, Guid? goalId = null, string? classification = null)
	{
		var selected = TaskClassification.Undecided;
		if (classification is not null && !TaskClassificationNames.TryParse(classification, out selected))
			return new { error = TaskClassificationNames.Expected };
		try
		{
			if (!TryReadDeadline(dueAt, out var dueDate, out var isDateOnly))
				return new { error = InvalidDeadline };

			var dto = await _service.CreateAsync(title, taskListId, description, dueDate, goalId: goalId, classification: selected, dueAtIsDateOnly: isDateOnly);
			return dto;
		}
		catch (KeyNotFoundException ex)
		{
			return new { error = ex.Message };
		}
	}

	[McpServerTool(Name = "taskitem_get", Idempotent = true, ReadOnly = true), Description("Get a task by id. IsRecurring identifies a stored series; recurring_task_get returns its schedule. classification is the current user choice. For a completed ordinary task classificationAtCompletion and goalIdAtCompletion are the values recorded then: an absent classificationAtCompletion means no snapshot exists (never substitute current values), while a present one without goalIdAtCompletion means there was no goal. dueAtIsDateOnly means that the deadline is a calendar date without a time. [TASK-LIFE-09] [TASK-LIFE-12]")]
	public async Task<object> GetTask(Guid id)
	{
		var dto = await _service.GetAsync(id);
		if (dto is null)
			return new { error = "Task not found" };
		return dto;
	}

	[McpServerTool(Name = "taskitem_list_items", Idempotent = true, ReadOnly = true), Description("List tasks (paginated, default 25 per page, max 100). If taskListId is provided, lists tasks by that list; otherwise lists all tasks. Ordered by planned focus date (soonest first, unscheduled last), then most recently updated. Returns { items, totalCount, offset, limit, hasMore }; increase offset to page when hasMore is true. Each item's description is a short preview — call taskitem_get for the full description. Set includeCompleted=true to also include completed tasks.")]
	public async Task<object> ListTasks(Guid? taskListId = null, bool onlyImportant = false, bool includeCompleted = false, int limit = 25, int offset = 0)
	{
		var page = taskListId.HasValue
			? await _service.ListByTaskListPagedAsync(taskListId.Value, includeCompleted, onlyImportant, offset, limit)
			: await _service.ListPagedAsync(includeCompleted, onlyImportant, offset, limit);

		return ToEnvelope(page);
	}

	[McpServerTool(Name = "taskitem_update"), Description("Update a task. Provide id and the fields to update (title, description, dueAt, or goalId). dueAt is for real deadlines only. Use a plain date such as 2026-10-05 when the user gave no time; dueAtIsDateOnly in the result confirms it. Set clearDueAt=true to remove the deadline without changing the focus date; clearing takes precedence over dueAt, even an invalid date. Omitted/null dueAt leaves the deadline unchanged. Set clearGoalId=true to remove the goal association. [TASK-LIFE-04] [TASK-LIFE-05] [TASK-LIFE-06] [TASK-LIFE-12]")]
	public async Task<object> UpdateTask(Guid id, string? title = null, string? description = null, string? dueAt = null, Guid? goalId = null, bool clearGoalId = false, bool clearDueAt = false)
	{
		try
		{
			DateTime? dueDate = null;
			var isDateOnly = false;
			if (!clearDueAt && !TryReadDeadline(dueAt, out dueDate, out isDateOnly))
				return new { error = InvalidDeadline };

			var dto = await _service.UpdateAsync(id, title, description, dueDate, goalId: goalId, clearGoalId: clearGoalId, clearDueAt: clearDueAt, dueAtIsDateOnly: isDateOnly);
			return dto;
		}
		catch (KeyNotFoundException ex)
		{
			return new { error = ex.Message };
		}
	}

	[McpServerTool(Name = "taskitem_list_by_goal", Idempotent = true, ReadOnly = true), Description("List tasks linked to a specific goal (paginated, default 25 per page, max 100). Ordered by planned focus date (soonest first, unscheduled last), then most recently updated. Returns { items, totalCount, offset, limit, hasMore }; increase offset to page when hasMore is true. Each item's description is a short preview — call taskitem_get for the full description. Set includeCompleted=true to also return completed tasks.")]
	public async Task<object> ListTasksByGoal(Guid goalId, bool includeCompleted = false, int limit = 25, int offset = 0)
	{
		var page = await _service.ListByGoalPagedAsync(goalId, includeCompleted, offset, limit);
		return ToEnvelope(page);
	}

	[McpServerTool(Name = "taskitem_assign"), Description("Assign a task to a different list.")]
	public async Task<object> AssignTaskToList(Guid taskId, Guid taskListId)
	{
		try
		{
			await _service.AssignToListAsync(taskId, taskListId);
			return new { success = true, taskId, taskListId };
		}
		catch (KeyNotFoundException ex)
		{
			return new { error = ex.Message };
		}
	}

	[McpServerTool(Name = "taskitem_complete"), Description("Complete an ordinary task by id. For recurring parents this ENDS THE WHOLE SERIES, never one occurrence; use task_occurrence_complete with taskId and occurrenceDate for performed work. [TASK-LIFE-01] [TASK-LIFE-08]")]
	public async Task<object> CompleteTask(Guid id, CancellationToken cancellationToken = default)
	{
		try
		{
			await _service.CompleteAsync(id, cancellationToken);
			return new { success = true, id };
		}
		catch (KeyNotFoundException ex)
		{
			return new { error = ex.Message };
		}
	}

	[McpServerTool(Name = "taskitem_reopen"), Description("Reopen a completed ordinary task by id. Recurring parents cannot be reopened: use recurring_task_successor_preview/apply kind Resume with an explicit start date. [TASK-LIFE-08]")]
	public async Task<object> ReopenTask(Guid id)
	{
		try
		{
			await _service.ReopenAsync(id);
			return new { success = true, id };
		}
		catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
		{
			return new { error = ex.Message };
		}
	}

	[McpServerTool(Name = "taskitem_delete"), Description("Move an active task to Trash by id. This is recoverable and does not permanently delete task data. A recurring series ends and preserves its occurrence history.")]
	public async Task<object> DeleteTask(Guid id, CancellationToken cancellationToken = default)
	{
		try
		{
			await _service.DeleteAsync(id, cancellationToken);
			return new { success = true, id };
		}
		catch (KeyNotFoundException ex)
		{
			return new { error = ex.Message };
		}
	}

	[McpServerTool(Name = "taskitem_list_trash", Idempotent = true, ReadOnly = true), Description("List tasks in Trash (paginated, default 25 per page, max 100). Returns { items, totalCount, offset, limit, hasMore }. Trashed tasks are excluded from normal task queries.")]
	public async Task<object> ListTrash(int limit = 25, int offset = 0, CancellationToken cancellationToken = default)
	{
		var page = await _service.ListTrashedPagedAsync(offset, limit, cancellationToken);
		return new
		{
			items = page.Items.Select(item => item with { Description = TruncateDescription(item.Description) }),
			page.TotalCount,
			page.Offset,
			page.Limit,
			page.HasMore
		};
	}

	[McpServerTool(Name = "taskitem_restore"), Description("Restore a task from Trash to its original task list. Fails safely if that list no longer exists. A recurring series remains ended with history intact; resume through a successor with an explicit start date.")]
	public async Task<object> RestoreTask(Guid id, CancellationToken cancellationToken = default)
	{
		try
		{
			await _service.RestoreAsync(id, cancellationToken);
			return new { success = true, id };
		}
		catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
		{
			return new { error = ex.Message };
		}
	}

	[McpServerTool(Name = "taskitem_set_important"), Description("Set or unset the important flag for a task. [TASK-LIFE-04]")]
	public async Task<object> SetTaskImportant(Guid id, bool isImportant)
	{
		try
		{
			var dto = await _service.UpdateAsync(id, isImportant: isImportant);
			return dto;
		}
		catch (KeyNotFoundException ex)
		{
			return new { error = ex.Message };
		}
	}

	[McpServerTool(Name = "taskitem_set_classification", Idempotent = true), Description("Record the user's explicit classification of a task or whole recurring series: Green (moves toward a result), Red (keeps what is achieved), Excluded (user declined to classify) or Undecided (reset the choice). Use only on the user's explicit command; discussing or suggesting a color is not a command. Changes no other field and no recorded completion. [TASK-COLOR-02] [TASK-COLOR-03] [TASK-COLOR-08]")]
	public async Task<object> SetTaskClassification(Guid id, string classification, CancellationToken cancellationToken = default)
	{
		if (!TaskClassificationNames.TryParse(classification, out var selected))
			return new { error = TaskClassificationNames.Expected };
		try
		{
			return await _service.SetClassificationAsync(id, selected, cancellationToken);
		}
		catch (KeyNotFoundException ex)
		{
			return new { error = ex.Message };
		}
	}

	[McpServerTool(Name = "taskitem_list_by_focus_date", Idempotent = true, ReadOnly = true), Description("List tasks by focus date (My Day / planned work date), paginated (default 25 per page, max 100). focusDate represents when you plan to work on the task, not the task deadline. If focusDate is empty, uses current UTC date. Opt in with calendarPeriod=today to resolve fresh local today using user calendar settings; do not also provide focusDate. This adds calendar metadata while preserving page fields. Reminders need not be enabled. Returns { items, totalCount, offset, limit, hasMore }; increase offset to page when hasMore is true. Each item's description is a short preview — call taskitem_get for the full description. Set includeCompleted=true to also include completed tasks.")]
	public async Task<object> ListTasksByFocusDate(string? focusDate = null, bool includeCompleted = false, int limit = 25, int offset = 0, string? calendarPeriod = null, CancellationToken cancellationToken = default)
	{
		PlanningPeriod? period = null;
		if (calendarPeriod is not null)
		{
			if (calendarPeriod != "today" || focusDate is not null)
				return new { error = "Use calendarPeriod=today without focusDate, or a legacy focusDate without calendarPeriod." };
			period = await _calendar.ResolveAsync(calendarPeriod, cancellationToken);
		}
		DateTime date;
		if (period is not null) date = period.FocusStart;
		else if (string.IsNullOrWhiteSpace(focusDate))
		{
			date = DateTime.UtcNow.Date;
		}
		else if (!TryParseFocusDate(focusDate, out date))
		{
			return new { error = "Invalid date format for focusDate" };
		}
		var page = await _service.ListByFocusDatePagedAsync(date, includeCompleted, offset, limit, cancellationToken);
		return period is null ? ToEnvelope(page) : new
		{
			items = page.Items.Select(ToListItem).ToList(), totalCount = page.TotalCount,
			offset = page.Offset, limit = page.Limit, hasMore = page.HasMore, calendar = period
		};
	}

	[McpServerTool(Name = "taskitem_set_focus_date"), Description("Set or clear the focus date (My Day / planned work date) for a task. Use this for ordinary weekly planning to decide when to work on a task. For series this only edits parent focus metadata; it cannot move or reschedule an occurrence. This is separate from dueAt, which is for real deadlines. Provide id and focusDate. If focusDate is empty, clears the focus date. [TASK-LIFE-07]")]
	public async Task<object> SetTaskFocusDate(Guid id, string? focusDate = null)
	{
		if (string.IsNullOrWhiteSpace(focusDate))
		{
			try
			{
				await _service.ClearFocusDateAsync(id);
				return new { success = true, id, focusDate = (string?)null };
			}
			catch (KeyNotFoundException ex)
			{
				return new { error = ex.Message };
			}
		}
		if (!TryParseFocusDate(focusDate, out var date))
			return new { error = "Invalid date format for focusDate" };
		try
		{
			await _service.SetFocusDateAsync(id, date);
			return new { success = true, id, focusDate = date };
		}
		catch (KeyNotFoundException ex)
		{
			return new { error = ex.Message };
		}
	}

	private const string InvalidDeadline = "Invalid date format for dueAt";

	/// <summary>Reads an optional deadline. Null and an empty string mean that none was given; any other unreadable text is invalid.</summary>
	/// <remarks>isDateOnly is true only when the text holds a date without a clock time or an offset.</remarks>
	private static bool TryReadDeadline(string? value, out DateTime? date, out bool isDateOnly)
	{
		date = null;
		isDateOnly = false;
		if (string.IsNullOrEmpty(value)) return true;
		if (!TryParseDeadline(value, out var parsed)) return false;
		date = parsed;
		// DateOnly also accepts some clock times, such as "2026-10-05T08:30" and "2026-10-05T 00:00".
		isDateOnly = !ClockTime().IsMatch(value) && parsed.TimeOfDay == TimeSpan.Zero
			&& DateOnly.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out _);
		return true;
	}

	/// <summary>Finds a clock time after any date format: digits around a colon, or a "T" between the date and the time.</summary>
	[GeneratedRegex(@"\d\s*[:Tt]\s*\d", RegexOptions.CultureInvariant)]
	private static partial Regex ClockTime();

	private static bool TryParseDeadline(string value, out DateTime date) =>
		// Preserve explicit instants; legacy date-only/offset-free values already represent UTC fields.
		DateTime.TryParse(value, CultureInfo.CurrentCulture,
			DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out date);

	private static bool TryParseFocusDate(string value, out DateTime date)
	{
		date = default;
		if (!DateTimeOffset.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.AssumeUniversal, out var parsed))
			return false;

		// Focus is a selected calendar date, not an instant. Retain legacy time fields too,
		// without converting either an explicit offset or an offset-free value to server-local time.
		date = DateTime.SpecifyKind(parsed.DateTime, DateTimeKind.Utc);
		return true;
	}

	/// <summary>
	/// Wraps a page in the tool envelope, projecting each task to the slim <see cref="TaskItemListDto"/>
	/// (no audit timestamps) with a truncated description preview. The shape tells the model the page
	/// bounds and whether to keep paging.
	/// </summary>
	private static object ToEnvelope(PagedResult<TaskItemDto> page) => new
	{
		items = page.Items.Select(ToListItem).ToList(),
		totalCount = page.TotalCount,
		offset = page.Offset,
		limit = page.Limit,
		hasMore = page.HasMore
	};

	private static TaskItemListDto ToListItem(TaskItemDto dto) => new(
		dto.Id,
		dto.Title,
		TruncateDescription(dto.Description),
		dto.IsCompleted,
		dto.IsImportant,
		dto.DueAt,
		dto.CompletedAt,
		dto.TaskListId,
		dto.FocusAt,
		dto.GoalId) { Classification = dto.Classification };

	private static string? TruncateDescription(string? description)
		=> string.IsNullOrEmpty(description) || description.Length <= DescriptionPreviewMaxLength
			? description
			: description[..DescriptionPreviewMaxLength] + TruncationSuffix;
}
