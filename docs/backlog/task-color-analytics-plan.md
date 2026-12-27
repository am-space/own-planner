# V1.3. Analytics and corrections to historical classifications

**Status:** Backlog

This plan builds on [V1.1 snapshots](../../openspec/specs/task-colors/spec.md) and [V1.2 suggestion rules](../../openspec/changes/suggest-task-colors/specs/task-colors/spec.md). Users see analytics in Reflection chat and on goal cards in Goals. A separate dashboard is outside V1.

## Goal card

Each row shows a total and counts for Green, Red, Undecided and Not classified. Show older completions without snapshots separately as “No data.” This label applies only to completion history.

| Row | What to count |
|---|---|
| Open tasks | All accessible unfinished tasks for this goal by current color, regardless of period. Each open series contributes one entry |
| Current week | Completions from the start of the week up to the time of viewing |
| Previous week | Completions during the entire previous calendar week |
| Current month | Completions from the start of the month up to the time of viewing |
| Previous month | Completions during the entire previous calendar month |

Use the time zone and start of week from the user's shared calendar. Include the start of each period. Exclude the end of the previous period, which coincides with the start of the current one. A completion may appear in both a weekly and a monthly row. Do not add these rows together.

Show the date of the goal's most recent green completion across all available history, or “No data.” Selecting a count opens the matching records. Open tasks use current fields. For historical rows, show the actual completions with matching snapshots, including individual occurrences. The ordinary Tasks filter uses current color and may return different results. The count must match the full set of records opened from it, including access rules and archived list exclusions.

## Reflection

- For the selected period, show the count and share of all completions for each state, followed by a breakdown by active goal. Show “No goal” separately and account for other goals and missing historical data so the user can reconcile the total. For an empty period, report that there were no completions and avoid division by zero.
- For each active goal, make the latest green completion date available across all recorded history. Distinguish no completions, only red among classified completions and incomplete data. If some tasks lack a classification, avoid describing all work as red.
- Until [V2](goal-types-plan.md), discuss all active goals under the same rules. The assistant may suggest a green step for next week. Creating a task or changing focus requires explicit consent. Exclude paused, achieved and cancelled goals from recommendations.
- Completion counts measure activity. They cannot establish the share of time spent, progress on a metric or the percentage of a goal achieved. There is no target proportion of green tasks.

## Data source

For completions, use the actual completion time and the historical color and goal link from the snapshot. Open tasks use current values. Include accessible user data outside Trash and archived lists. For an ordinary task, count the latest completion that is still in effect. For a series, count each completed occurrence separately, including work done on a different day. Skipping, cancellation and series closure do not count as completions.

Changing the current goal or color leaves the recorded result intact. If the historical goal is unavailable, keep the completion separate from the current goal. Never automatically treat older records without snapshots as Undecided or as having no goal. Never infer historical links from current fields.

## Explicit corrections

Provide a “Change completion classification” action on the completed task card. For an occurrence, show the series and original date. Change only the selected completion's historical color. Preserve its time, historical goal, current task or series classification and all other occurrences. Refresh statistics and the latest green completion date after the correction.

During a review, Reflection proactively suggests classifications for completions whose snapshots say Undecided. Skip the suggestion when there are no eligible records. Consider the task content and available information about the historical goal. Leave the decision to the user when context is insufficient. Respect explicit opt-outs. Apply the [conversation memory rules](../../openspec/changes/suggest-task-colors/specs/task-colors/spec.md) (TASK-COLOR-15) separately to each completion. For an ordinary task completed again after reopening, use the new completion time. For an occurrence, use its series and original date.

The user can confirm the entire group shown, correct individual suggestions or defer the review. Recalculate the report only after the user confirms a historical change. If the task has been reopened or the completion has been replaced or corrected in another window, never apply a stale suggestion to the new result.

## Acceptance scenarios

| Given and action | Expected result |
|---|---|
| TASK-COLOR-05. A goal has one open task in each state and a fifth task in an archived list | Each of the four groups shows one task. Opening each group returns the count shown |
| A green task for goal A is completed, recolored and moved to B | Goal A's historical row and the records opened from it retain the green completion. It does not appear under B |
| A task is reopened and completed as red under a different goal | The first completion disappears. Only the new time, color and goal count |
| Friday's occurrence is completed on Monday across a week boundary | It counts toward the week containing Monday. Closing the series adds no completion |
| The user corrects the color of one of two completions in a series | The affected weekly and monthly totals change. The series color, other completion, time and historical goal remain intact |
| Reflection has an Undecided completion, an explicit opt-out and an older record without a snapshot | AI suggests a classification only for the first. The report stays unchanged until confirmation. Unknown historical data appears separately |
| The month changes in the middle of a week | The user's calendar boundaries apply. The previous month covers the full month and the current month covers only the elapsed portion |
| There are no completions in the period | The card shows zeros and Reflection reports no completions. The latest green step before the period remains visible |
