# Design

## Context

The [V1.2 change](proposal.md) builds on the [current specification](../../specs/task-colors/spec.md) and [ADR-0044](../../../docs/adr/0044-task-colors-and-completion-snapshots.md). The `taskitem_set_classification` tool already saves colors, and `TaskClassificationGuidance` prohibits the model from choosing a color on its own. Chat already uses a similar approach to linking tasks to goals. `TaskGoalLinkConversationState` and the local `task_goal_link_choice` tool keep suggestions separate from conversation history ([ADR-0028](../../../docs/adr/0028-task-goal-link-suggestions.md)).

## Goals / Non-Goals

- Give the model accurate data for suggestions. Enforce conversation memory, writes only after a user reply, protection of intervening choices and mode permissions in code.
- Model instructions guide interpretation of the task, timing of suggestions and interpretation of replies. Automated tests check these behaviors in scripted conversations. The owner checks live model behavior using the list in [tasks.md](tasks.md).
- Avoid new tables, migrations, settings, background processing and a separate color write path.

## Decisions

### 1. Data for suggestions

Extend `planning_work_query`, which is already available in Day Work, Week Planning and General skills. It applies calendar, recurrence, Trash and archive rules and returns the description and goal.

- Extend `PlanningWorkSource` with the current `classification`. The field also appears in `task_occurrence_history`, where it reflects the current series color like the other source fields. The occurrence fact snapshot remains separate.
- Add an optional `classification` filter using exact names from `TaskClassificationNames`. Apply it before counting and pagination.

For suggestions, the model queries the day or week with `status=Pending` and `classification=Undecided`. It obtains the boundaries from the calendar context and the goal's purpose and metric through `goal_get`. For a goal in the `NeedsDecision` state defined in section 5, use `taskitem_list_by_goal`, which already includes color, and `taskitem_get` for the description. Leave daily and weekly reports unchanged because they contain limited examples and cannot supply the full set of matches.

### 2. Memory and suggestion groups

Add `TaskColorConversationState` and a chat-local `task_color_choice` tool to Application, following the pattern of `TaskGoalLinkConversationState`.

| Action | Arguments | Result |
|---|---|---|
| `offer` | `choices` containing 1–5 pairs of `taskId` and `classification` (`Green` or `Red`), optional `requestedByUser` | Replaces the previous group as the latest group. Without `requestedByUser`, reject the entire group if it contains a task already shown |
| `defer` | `taskIds` from the latest group | Removes those tasks from the group while retaining the record that they were shown |

- Call the tool before presenting the suggestions in the response. If the tool rejects the call, the model omits the suggestion.
- A successful color write removes the task from the group, following the handling of `taskitem_link_goal`. A general confirmation applies to the remaining tasks in the latest group.
- Pass the state into the request's system context as data. It grants no permissions. The state survives history compaction and session restoration. `ResetChatSession` clears it, so switching modes or starting a new conversation resets memory.
- On request failure or cancellation, restore the previous state. Otherwise a task could count as shown even though the user never saw it.
- Enable the tool in `task_management`, Week Planning and Day Work. Keep it private to chat and unavailable to external MCP clients. Update the history compaction instructions.

### 3. Writes

The model saves each choice through the existing `taskitem_set_classification` tool. Add an optional `expectedClassification` parameter.

- When the parameter is present, Application checks in a single `MutateAsync` transaction that the task is incomplete, the series is open, the list is outside the archive and the current color matches the expected one. If a check fails, return an `error` with the reason and skip the write. Another user's task, a missing task and a task in Trash still return `not found`.
- Check the list's archive status inside the same transaction. The repository currently passes only the task to the mutation, so extend the operation following the pattern of `LinkToActiveGoalAsync`.
- When the parameter is absent, retain V1.1 behavior, including for tasks in archived lists and completed tasks.

The chat adapter enforces two rules independently of the model.

1. If a task appears in a group shown during the current user request, reject any attempt to save its color during that same request.
2. For a task in the latest group, the adapter supplies `expectedClassification=Undecided` if the model omitted it and rejects any other value.

Avoid a separate tool for saving the entire group. Individual responses already show partial results and reasons, and the user's confirmed choices may differ from the suggestions.

### 4. Chat instructions

Split `TaskClassificationGuidance`. The shared part retains the V1.1 rules for quick capture without color questions and discussion without color changes. Add suggestion rules only to Day Work, Week Planning and the `weekly_planning` skill to avoid conflicting instructions in other modes.

- In Day Work and Week Planning, suggestions follow the plan. In General, the `weekly_planning` skill allows suggestions only on explicit request. During Weekly Review in Week Planning, use the review's target week and show suggestions after the tasks.
- Keep color suggestions and suggestions to link tasks to goals in separate questions so a single “Yes” cannot apply to both.
- The task planning agent remains prohibited from choosing or suggesting colors.

### 5. Green steps

Add a shared read-only tool `goal_step_report_get` with a required `calendarPeriod` (`today`, `thisWeek`, `nextWeek`, `nextSevenDays`) and an optional `withoutGreenStepOnly`.

For each active goal, return its ID, title, metric, open task counts by the four color states, number of scheduled green tasks, one state and up to three example tasks with a series flag and focus date. A pure function in Application determines the state using the first matching rule in the table.

| `step` | Condition |
|---|---|
| `NoOpenTasks` | No open tasks |
| `GreenPlanned` | At least one green task is scheduled |
| `GreenUnplanned` | At least one task is green and none of the green tasks are scheduled |
| `NeedsDecision` | No green tasks and at least one Undecided task |
| `RedOnly` | No green or Undecided tasks and at least one red task |
| `NotClassified` | All tasks are Not classified |

With `withoutGreenStepOnly`, keep goals without an open green task. This includes all states except the two green states. Totals are independent of the number of examples.

Read a single snapshot through the user context. Use the access rules from `WeeklyReviewStore.GoalDataAsync` and the shared occurrence calculation from `IPlanningWorkReader`. Preserve `NoNextStep`, `ActiveGoalsWithoutActiveTasks` and goal ordering in Weekly Review. They answer a different question and reminders already rely on them.

Enable the tool in Week Planning and the `weekly_planning` skill. Leave it out of Day Work, which deals with the day's tasks. Goal overviews belong to weekly planning. System Analysis and Global Planning keep their existing tool sets.

### 6. Weekly Review

Add `classification` to `WeeklyReviewTask` for ordinary tasks and series. Send it as a string on every transport, including HTTP. On the page, show the icon and label from `taskColors.ts` without a menu. Editing remains available in Tasks and chat. Extract the icon mapping from `TaskColorControl` to avoid duplication. In `/review`, append the label to the title according to TASK-COLOR-17.

## Risks / Trade-offs

- The model may suggest a color at the wrong time or misunderstand the task. Limit group size, require a reply before saving and have the owner check the live model before release.
- The model may save a color without presenting a group through `task_color_choice`. As in V1.1, the code cannot detect that case. Keep the rule in the instructions and test it through conversations.
- Extra reads increase response size during planning. Make one bounded query and avoid loading data when entering a mode. Measure the increase in tool descriptions and instructions and report it in the PR.
- Restarting the server clears suggestion memory along with the conversation. Deferred tasks may appear again. An explicit opt-out persists on the task.
- Changing a series color updates its revision and invalidates a previously issued `guardToken`, as in V1.1. After saving a color during review, the assistant reads the occurrences again.

## Migration Plan

No migrations or settings are required. Rolling back to v2.6.0 is safe for the data because colors saved through suggestions are indistinguishable from manual selections.
