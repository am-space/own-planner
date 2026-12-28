using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OwnPlanner.Application.Common;
using OwnPlanner.Application.Planner;
using OwnPlanner.Domain.Goals;
using OwnPlanner.Domain.Tasks;
using OwnPlanner.Application.Tasks;
using OwnPlanner.Web.Server.Services;

namespace OwnPlanner.Web.Server.Controllers;

/// <summary>
/// Authenticated access to the current user's planner workspace and recoverable task Trash.
/// </summary>
[ApiController]
[Route("api/planner")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlannerController(
	IPlannerReadService plannerReadService,
	ITaskItemService taskItemService,
	IPerUserAppInitializationService initializationService) : ControllerBase
{
	[HttpGet("tasks")]
	[EndpointDescription("List tasks with optional filters. The classification filter uses the current choice, including for completed tasks. [TASK-COLOR-04]")]
	public async Task<ActionResult<PagedResult<PlannerTaskSummaryDto>>> GetTasks(
		[FromQuery] string? search = null,
		[FromQuery] PlannerTaskStatus status = PlannerTaskStatus.Open,
		[FromQuery] bool important = false,
		[FromQuery] Guid? taskListId = null,
		[FromQuery] Guid? contextId = null,
		[FromQuery] Guid? goalId = null,
		[FromQuery] int offset = 0,
		[FromQuery] int limit = PlannerReadDefaults.DefaultPageSize,
		[FromQuery] string? classification = null,
		CancellationToken cancellationToken = default)
	{
		TaskClassification? selected = null;
		if (classification is not null)
		{
			if (!TaskClassificationNames.TryParse(classification, out var parsed)) return InvalidClassification();
			selected = parsed;
		}
		await EnsurePlannerInitializedAsync(cancellationToken);
		return Ok(await plannerReadService.QueryTasksAsync(
			new PlannerTaskQuery(search, status, important, taskListId, contextId, goalId, offset, limit, selected),
			cancellationToken));
	}

	[HttpGet("tasks/trash")]
	public async Task<ActionResult<PagedResult<TrashedTaskItemDto>>> GetTaskTrash(
		[FromQuery] int offset = 0,
		[FromQuery] int limit = PlannerReadDefaults.DefaultPageSize,
		CancellationToken cancellationToken = default)
	{
		await EnsurePlannerInitializedAsync(cancellationToken);
		if (offset < 0 || limit is < 1 or > PlannerReadDefaults.MaximumPageSize)
			return BadRequest(new ProblemDetails { Title = "Invalid paging", Detail = $"Offset must be non-negative and limit must be between 1 and {PlannerReadDefaults.MaximumPageSize}." });
		return Ok(await taskItemService.ListTrashedPagedAsync(offset, limit, cancellationToken));
	}

	[HttpPost("tasks/trash/{id:guid}/restore")]
	public async Task<IActionResult> RestoreTask(Guid id, CancellationToken cancellationToken = default)
	{
		await EnsurePlannerInitializedAsync(cancellationToken);
		try
		{
			await taskItemService.RestoreAsync(id, cancellationToken);
			return Ok(new { success = true, id });
		}
		catch (KeyNotFoundException)
		{
			return NotFound();
		}
		catch (InvalidOperationException ex)
		{
			return Conflict(new ProblemDetails { Title = "Task cannot be restored", Detail = ex.Message });
		}
	}

	[HttpDelete("tasks/trash/{id:guid}")]
	public async Task<IActionResult> PermanentlyDeleteTask(Guid id, CancellationToken cancellationToken = default)
	{
		await EnsurePlannerInitializedAsync(cancellationToken);
		try
		{
			await taskItemService.PermanentlyDeleteAsync(id, cancellationToken);
			return Ok(new { success = true, id });
		}
		catch (KeyNotFoundException)
		{
			return NotFound();
		}
		catch (InvalidOperationException ex)
		{
			return Conflict(new ProblemDetails { Title = "Task cannot be permanently deleted", Detail = ex.Message });
		}
	}

	[HttpGet("tasks/{id}")]
	[EndpointDescription("Get one task with its full details. A task outside the user's data is reported as missing. [TASK-LIFE-09]")]
	public async Task<ActionResult<PlannerTaskDetailDto>> GetTask(
		Guid id,
		CancellationToken cancellationToken = default)
	{
		await EnsurePlannerInitializedAsync(cancellationToken);
		var task = await plannerReadService.GetTaskAsync(id, cancellationToken);
		return task is null ? NotFound() : Ok(task);
	}

	/// <summary>Records the user's classification of one task or series. Trashed, missing and foreign tasks are all 404.</summary>
	[HttpPut("tasks/{id:guid}/classification")]
	[EndpointDescription("Change the classification of a task or recurring series without changing other fields or recorded completions. [TASK-COLOR-03] [TASK-COLOR-08]")]
	public async Task<ActionResult<TaskClassificationResponse>> SetTaskClassification(
		Guid id,
		[FromBody] SetTaskClassificationRequest request,
		CancellationToken cancellationToken = default)
	{
		if (!TaskClassificationNames.TryParse(request.Classification, out var classification)) return InvalidClassification();
		await EnsurePlannerInitializedAsync(cancellationToken);
		try
		{
			var task = await taskItemService.SetClassificationAsync(id, classification, cancellationToken);
			return Ok(new TaskClassificationResponse(task.Id, task.Classification.ToContractName()));
		}
		catch (KeyNotFoundException)
		{
			return NotFound();
		}
	}

	[HttpGet("goals")]
	public async Task<ActionResult<PagedResult<PlannerGoalSummaryDto>>> GetGoals(
		[FromQuery] string? search = null,
		[FromQuery] PlannerGoalStatus status = PlannerGoalStatus.Active,
		[FromQuery] GoalHorizon? horizon = null,
		[FromQuery] int offset = 0,
		[FromQuery] int limit = PlannerReadDefaults.DefaultPageSize,
		CancellationToken cancellationToken = default)
	{
		await EnsurePlannerInitializedAsync(cancellationToken);
		return Ok(await plannerReadService.QueryGoalsAsync(
			new PlannerGoalQuery(search, status, horizon, offset, limit),
			cancellationToken));
	}

	[HttpGet("goals/{id}")]
	public async Task<ActionResult<PlannerGoalDetailDto>> GetGoal(
		Guid id,
		CancellationToken cancellationToken = default)
	{
		await EnsurePlannerInitializedAsync(cancellationToken);
		var goal = await plannerReadService.GetGoalAsync(id, cancellationToken);
		return goal is null ? NotFound() : Ok(goal);
	}

	[HttpGet("notes")]
	public async Task<ActionResult<PagedResult<PlannerNoteSummaryDto>>> GetNotes(
		[FromQuery] string? search = null,
		[FromQuery] bool pinned = false,
		[FromQuery] Guid? noteListId = null,
		[FromQuery] Guid? contextId = null,
		[FromQuery] Guid? goalId = null,
		[FromQuery] int offset = 0,
		[FromQuery] int limit = PlannerReadDefaults.DefaultPageSize,
		CancellationToken cancellationToken = default)
	{
		await EnsurePlannerInitializedAsync(cancellationToken);
		return Ok(await plannerReadService.QueryNotesAsync(
			new PlannerNoteQuery(search, pinned, noteListId, contextId, goalId, offset, limit),
			cancellationToken));
	}

	[HttpGet("notes/{id}")]
	public async Task<ActionResult<PlannerNoteDetailDto>> GetNote(
		Guid id,
		CancellationToken cancellationToken = default)
	{
		await EnsurePlannerInitializedAsync(cancellationToken);
		var note = await plannerReadService.GetNoteAsync(id, cancellationToken);
		return note is null ? NotFound() : Ok(note);
	}

	[HttpGet("filter-options")]
	public async Task<ActionResult<PlannerFilterOptionsDto>> GetFilterOptions(
		CancellationToken cancellationToken = default)
	{
		await EnsurePlannerInitializedAsync(cancellationToken);
		return Ok(await plannerReadService.GetFilterOptionsAsync(cancellationToken));
	}

	private BadRequestObjectResult InvalidClassification() => BadRequest(new ProblemDetails
	{
		Title = "Invalid classification",
		Detail = TaskClassificationNames.Expected
	});

	private Task EnsurePlannerInitializedAsync(CancellationToken cancellationToken)
		=> initializationService.EnsureInitializedAsync(
			User.GetRequiredPlannerSessionContext("planner"),
			cancellationToken);
}

/// <summary>Classification must be exactly Undecided, Green, Red or Excluded; an omitted value is rejected.</summary>
public sealed record SetTaskClassificationRequest(string? Classification);

/// <summary>The saved classification of one task.</summary>
public sealed record TaskClassificationResponse(Guid Id, string Classification);
