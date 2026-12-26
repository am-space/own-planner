using FluentAssertions;
using OwnPlanner.Application.Chat;

namespace OwnPlanner.Application.Tests.Chat;

public sealed class ModePermissionSnapshotTests
{
	// Frozen from merged d704568 before #59, with explicit additions for #62, #68, #70, #75, the daily read in #77 and narrow Reflection actions in #76.
	// Do not derive expected permissions from production groups.
	private static readonly Dictionary<PlanningMode, string[]> Expected = new()
	{
		[PlanningMode.GlobalPlanning] = [ "recurring_task_get", "planning_work_query", "task_occurrence_history", "task_occurrence_get", "task_goal_link_choice", "taskitem_link_goal", "goal_list", "goal_get", "goal_create", "goal_update", "goal_delete", "context_list", "context_get", "context_create", "context_update", "context_delete", "tasklist_all", "tasklist_get", "tasklist_create", "tasklist_update", "tasklist_archive", "tasklist_unarchive", "tasklist_delete", "notelist_all", "notelist_get", "notelist_create", "notelist_update", "notelist_archive", "notelist_unarchive", "notelist_delete", "noteitem_list_items", "noteitem_list_by_goal", "noteitem_get", "noteitem_create", "noteitem_update", "noteitem_assign", "noteitem_pin", "noteitem_unpin", "noteitem_delete", "taskitem_list_items", "taskitem_list_by_goal", "taskitem_list_by_focus_date", "taskitem_get", "taskitem_list_trash", "taskitem_restore", "strategic_report_get", "datetime_get_current", "search_agent_call", "task_planning_agent_call" ],
		[PlanningMode.WeekPlanning] = [ "recurring_task_get", "planning_work_query", "task_occurrence_history", "task_occurrence_get", "task_occurrence_complete", "task_occurrence_cancel", "recurring_task_end", "recurring_task_create", "recurring_task_configure", "recurring_task_successor_preview", "recurring_task_successor_apply", "calendar_period_get", "task_goal_link_choice", "taskitem_link_goal", "goal_list", "goal_get", "goal_create", "goal_update", "tasklist_all", "tasklist_get", "tasklist_create", "tasklist_update", "tasklist_archive", "tasklist_unarchive", "tasklist_delete", "taskitem_list_items", "taskitem_list_by_focus_date", "taskitem_list_by_goal", "taskitem_get", "taskitem_create", "taskitem_update", "taskitem_assign", "taskitem_set_focus_date", "taskitem_set_important", "taskitem_set_classification", "taskitem_complete", "taskitem_reopen", "taskitem_delete", "taskitem_list_trash", "taskitem_restore", "weekly_report_get", "weekly_review_settings_get", "weekly_review_configure", "weekly_review_open", "weekly_review_occurrences", "weekly_review_transition", "weekly_review_offer", "weekly_review_apply", "datetime_get_current", "search_agent_call" ],
		[PlanningMode.DayWork] = [ "recurring_task_get", "planning_work_query", "task_occurrence_history", "task_occurrence_get", "task_occurrence_complete", "task_occurrence_cancel", "recurring_task_end", "recurring_task_successor_preview", "calendar_period_get", "day_report_get", "task_goal_link_choice", "goal_list", "goal_get", "taskitem_link_goal", "taskitem_list_by_focus_date", "taskitem_list_items", "taskitem_get", "taskitem_create", "taskitem_complete", "taskitem_reopen", "taskitem_set_focus_date", "taskitem_set_important", "taskitem_set_classification", "tasklist_all", "tasklist_get", "notelist_all", "noteitem_create", "datetime_get_current" ],
		[PlanningMode.Reflection] = [ "recurring_task_get", "planning_work_query", "task_occurrence_history", "task_occurrence_get", "taskitem_create", "noteitem_assign", "calendar_period_get", "goal_list", "goal_get", "goal_update", "notelist_all", "notelist_get", "notelist_create", "notelist_update", "noteitem_list_items", "noteitem_list_by_goal", "noteitem_get", "noteitem_create", "noteitem_update", "tasklist_all", "tasklist_get", "taskitem_list_items", "taskitem_list_by_goal", "taskitem_get", "reflection_report_get", "datetime_get_current", "search_agent_call" ],
		[PlanningMode.SystemAnalysis] = [ "recurring_task_get", "planning_work_query", "task_occurrence_history", "task_occurrence_get", "goal_list", "goal_get", "context_list", "context_get", "tasklist_all", "tasklist_get", "taskitem_list_items", "taskitem_list_by_focus_date", "taskitem_get", "notelist_all", "notelist_get", "noteitem_list_items", "noteitem_get", "strategic_report_get", "datetime_get_current" ],
	};

	[Fact]
	public void SpecializedModes_PreserveDirectAndDelegatedPermissions()
	{
		foreach (var (mode, expected) in Expected)
		{
			var config = ModeConfig.All[mode];
			config.AllowedTools.Should().BeEquivalentTo(expected, because: mode.ToString());
			var runtime = new ChatSkillRuntime(ChatToolPolicy.ForMode(config), expected);
			runtime.ActiveTools.Should().BeEquivalentTo(expected);
		}
		TaskPlanningMcpAdapter.WriteTools.Should().BeEquivalentTo("task_occurrence_complete", "task_occurrence_cancel", "recurring_task_end", "recurring_task_create", "recurring_task_configure", "recurring_task_successor_apply", "tasklist_create", "tasklist_update", "taskitem_create", "taskitem_update", "taskitem_assign", "taskitem_set_focus_date", "taskitem_set_important", "taskitem_set_classification", "taskitem_complete", "taskitem_delete");
	}
}
