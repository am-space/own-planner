# V1.2. Task classification during daily and weekly planning

**Status:** Backlog

The [current V1.1 specification](../../openspec/specs/task-colors/spec.md) covers manual selection and completion snapshots. This plan covers suggestions during daily and weekly planning. [V1.3](task-color-analytics-plan.md) covers analytics and [V2](goal-types-plan.md) covers goal types.

## User scenario

The user asks to plan the day. The assistant prepares the plan first, then suggests classifications for tasks that still need a decision. Following [Maxim Dorofeev's approach](https://club.mnogosdelal.ru/post/1472/), the purpose of an action depends on the person's goal. Interviewing a customer may move a service closer to launch, while renewing its domain keeps it running. The assistant briefly explains each suggestion and leaves the decision to the user.

## AI suggestions

1. In Day Work, consider open tasks for the day under discussion. In Week Planning, consider open tasks for the selected week. Use the existing calendar and access rules. Offer suggestions proactively during planning. Quick capture, opening a chat or making an unrelated request does not trigger a review.
2. Consider only Undecided tasks. Use the title, description, goal link and the goal's purpose and metric. Tasks without a goal can also be classified. Leave a task Undecided when context is insufficient. Neither a deadline nor importance alone determines the color.
3. Show one compact group of suggestions. The user can accept all, select a subset, correct suggestions, opt out of classifying a specific task or defer the review. A general “Apply” command applies only to the most recent unambiguous group. Never change data based on an assumption, silence or a reply of “Later.”
4. On confirmation, change only the current classification of the selected tasks within the mode's permissions. For a series, explain that the choice applies to the whole series. Recheck that each task is still current before writing. List skipped, changed or inaccessible tasks separately and preserve any intervening choices. Leave focus date, deadline and goal unchanged unless requested separately.
5. Omit the question when there are no suggestions. Keep planning available throughout the review. Users can explicitly ask to revisit deferred suggestions.

## Conversation memory

- Remember tasks already suggested and choices awaiting a decision only within the current conversation. Use the series ID to group occurrences. After “Later,” an ignored suggestion or a repeated request for the plan, do not automatically suggest the same task again. New tasks remain eligible.
- An explicit request allows another review. Starting a new conversation or switching modes resets suggestion memory. There are no separate database records, daily limits or shared limits across modes.
- An explicit “Don't classify this task” saves Not classified. The assistant stops suggesting that task, even after the conversation resets. Users can bring it back into review by manually selecting Undecided.
- Suggestions in Reflection follow the same memory rules, tracking each completion separately as described in [V1.3](task-color-analytics-plan.md).

## Goal analysis

In V1, apply the same rules to all active goals. Exclude paused, achieved and cancelled goals from recommendations. Their accessible tasks retain their colors and links. On request, show all active goals without an open green task. Offer an overview of goals during weekly planning. In Day Work, discuss actions relevant to the day.

| Goal state | Suggested response |
|---|---|
| No open tasks | Help formulate the next step using the description, metric and existing tasks |
| No green tasks and some decisions deferred | First suggest classifications for eligible tasks, respecting conversation memory |
| All classified tasks are red | Explain that the marked actions maintain the result and suggest a step toward further progress |
| All tasks explicitly excluded from classification | Avoid suggesting color changes or drawing conclusions about the nature of the work |
| Green tasks exist but none are scheduled for the period | Suggest choosing an existing task and a focus date |
| A green step is already planned | Show it and avoid creating a duplicate |

Distinguish “no open tasks” from “no open green tasks.” Preserve the existing indicator for a missing next step. A deadline alone does not put an ordinary task in focus. For series, check pending occurrences in the relevant period when evaluating the plan. Count accessible, unfinished tasks and series outside Trash and archived lists. Count each open series once.

In Weekly Review, show the colors of unfinished tasks from previous weeks. On request, highlight green tasks and suggest which ones to bring back into focus. Viewing the review leaves data and selection rules intact. Do not prescribe a share of green tasks or automatically change a goal's metric or status.

## Acceptance scenarios

| Given and action | Expected result |
|---|---|
| After quick capture, the user asks for a daily plan | Capture asks no color questions. The plan includes a suggestion with a reason |
| Of three suggestions, the user accepts the first, corrects the second and defers the third | Two decisions are saved. The third task remains Undecided |
| The user repeats the request in the same conversation after a new task appears | Only the new task is suggested automatically. The deferred task is available on explicit request |
| The user explicitly opts out for one task, says “Later” for another and switches modes | Only the deferred task is eligible at the next relevant planning session |
| TASK-COLOR-06. The last green task is completed and two red tasks remain | The goal appears among those without open green steps. The general indicator for no open tasks stays false. Reopening the task restores the green step |
| A green task has a Friday deadline and no focus date | The step exists but is still unscheduled. Once the user selects a date within the week, the assistant stops suggesting that they schedule it |
| Weekly Review shows a green task carried over from a previous week | The task can be highlighted without changing focus. Moving it requires an explicit request |
