# Version 2. Development and maintenance goals

**Status:** Backlog

## Motivation

With [task color planning](task-colors-plan.md) and
[completion analytics](task-color-analytics-plan.md) in place, the user wants different
recommendations for “Launch a paid version of OwnPlanner” and “Keep OwnPlanner available.”
For the first goal, it helps to identify the next step toward launch. For the second,
it matters more to check for overdue commitments and work that needs attention soon.

## How users set a goal type

Through chat or MCP, users can set the type when creating a goal, change it later or clear it.
The list and goal card show the type. Users can filter by type in Goals.
All existing goals initially have no type.

| Type | User intent | Main review question |
|---|---|---|
| Development | Achieve a new result | What step will I take next, and when? |
| Maintenance | Maintain the level already achieved | What needs attention to maintain this result? |
| Unspecified | Defer the choice of type | Which tasks are open and what have I already done? |

Goal type and task color are independent choices. A maintenance goal can have a green
task such as “Automate certificate renewal,” and a development goal can have a red task
such as “Renew the domain.” Changing the type preserves all links, colors, deadlines,
goal status and the goal's metric.

## Planning and review

### Development goals

The goal card shows the date of the most recently completed green step and the open green
tasks. During weekly planning, the assistant checks whether any of them are in focus for the week.

- If there are no open green tasks, the assistant suggests defining a concrete action.
- If there are open green tasks but none are scheduled for the week, it suggests choosing a task and date.
- If a step is already planned, it shows the step and avoids suggesting a duplicate.

In Reflection, users see which goals had only red tasks completed during the period and which
had no completions at all. The report shows Undecided tasks and explicit opt-outs separately.
When either is present, it avoids describing all work as red.

### Maintenance goals

The goal card and weekly review show open overdue red tasks, red tasks due in the selected
week and open red tasks without a deadline. An overdue task due within the week appears
once in the overdue group. Green tasks are optional. General deadline reminders continue
to apply to tasks of any color.

In Reflection, the assistant shows tasks completed during the period and separately lists
commitments overdue at the time of review. If the goal has no overdue tasks, the user
sees that explicitly. Assessing service health still requires availability data.

### Goals without a type and tasks without a goal

Goals without a type retain the summaries and on-demand search from the first version.
The assistant skips type-specific recommendations for these goals. Paused, achieved and
cancelled goals are excluded from planning suggestions.

Users can ask to review green tasks without a goal. If several tasks share a theme,
the assistant suggests a suitable existing goal or wording for a new one. The user
chooses which tasks to link or leaves them independent.

## Acceptance scenarios

| Given and action | Expected result |
|---|---|
| Two active goals of different types have only red tasks | The assistant suggests choosing a green step only for the development goal |
| A development goal's green step is scheduled for Wednesday of the selected week | The review shows the task and date. The assistant does not suggest scheduling it again |
| A maintenance goal has one overdue red task, one due at the end of the week and one without a deadline | The user sees three distinct tasks in the appropriate groups, without duplicates or false overdue flags |
| The user changes a goal from development to maintenance | The next review uses the new type. The tasks, their colors, the goal metric and status stay the same |
| An active goal without a type has no open green tasks | The goal appears in general searches on request. The assistant does not automatically suggest a green step |
| The user declines a suggestion to group three green tasks without a goal | No goal is created and the tasks remain unlinked |

Version 2 introduces no productivity score, required proportion of green tasks or
automatic goal achievement. Drawing conclusions about repeated rescheduling would
require a separate history of focus date changes.
