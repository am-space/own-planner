# Design

## Context

The [V1.1 change](proposal.md) involves two units of work. In Tasks, one row represents an ordinary task or an entire series. In history, each occurrence has its own `(TaskId, OccurrenceDate)` pair. Today `TaskItem.Complete` sets the completion time only for ordinary tasks, while `TaskOccurrenceFact` stores the status and time of a specific occurrence. `TaskList.Color` controls the appearance of a list. The [planner](../../../../docs/planner-workspace.md) supports task viewing and currently limits HTTP writes to Trash operations.

## Goals / Non-Goals

- Support the same choices in the web interface and tools across all transports, atomic completion and verifiable snapshots. The [specification](specs/task-colors/spec.md) lists the scenarios.
- Preserve chat permissions, time rules, recurrence semantics, weekly review criteria and page sizes. Avoid a full task version history and background processing. V1.3 will introduce a separate action to correct history.

## Decisions

### 1. Current value and snapshot

Introduce a Domain enum with fixed values and an explicit mapping to contract strings.

| Value | Contract | Name in specification | UI label | Meaning |
|---|---|---|---|---|
| 0 | Undecided | Undecided | Undecided | Decision deferred |
| 1 | Green | Green | Green | Progress |
| 2 | Red | Red | Red | Maintenance |
| 3 | Excluded | Not classified | Not classified | Explicit opt-out |

The current `TaskItem.Classification` is required. Store the nullable pair `ClassificationAtCompletion` and `GoalIdAtCompletion` on both ordinary tasks and occurrence facts. A separate event table would complicate reopening a task, which removes the previous result by agreement. The list's display color cannot distinguish a deferred decision from an explicit opt-out.

| State | Snapshot color | Snapshot goal |
|---|---|---|
| Completion before the upgrade | null | null |
| New completion without a goal | Any of the four values, including 0 | null |
| New completion with a goal | Any of the four values | ID at the time of recording |
| No completion, series closed, occurrence skipped or cancelled | null | null |

Status and time distinguish an older completion from the absence of a completion. The goal ID is a soft reference like the current `GoalId`. Deleting or renaming a goal leaves the ID intact. Do not store the historical name or infer previous links.

### 2. Writes and concurrent changes

- In `TaskItem`, selecting a valid state changes only the current classification. Preserve `UpdatedAt` because Tasks uses it for sorting and Weekly Review uses it to check whether an ordinary task is still current. For a series, increment `RecurrenceRevision` to prevent a stale write from restoring the old color. As with other series edits, changing the series color requires refreshing previously issued occurrence `guardToken` values and schedule change previews. Converting a task into a series preserves its color. In `CreateRecurrenceSuccessor`, copy it alongside importance and goal for Replace and Resume. Copy only the current state, leaving snapshots and facts behind.
- Populate the snapshot once when an ordinary task transitions to completed through `Complete`. In `Reopen`, clear both fields along with the time. Administratively closing a series, including from Trash, creates no completion.
- Use the shared `RecurringTaskLifecycle.ApplyOccurrenceAsync` path for MCP and `WeeklyReviewActions`. Read the source series inside the existing transaction when recording Completed, including when correcting Skipped. For a past date, save the specified time and the values known at the time of recording. The earlier series state cannot be reconstructed retroactively. Return an existing Completed fact before recomputing the snapshot. Extend `TaskOccurrenceFactRow.ToFact` and `SeriesTransaction.PutFactAsync` symmetrically.
- In `Application`, provide a shared operation for explicit color selection with scope checks. In Infrastructure, read the current row and save it within a single transaction on the user context, following `LinkToActiveGoalAsync`. Use the same approach when completing and reopening ordinary tasks. Avoid saving an entire stale entity via `PlannerRepositoryBase.UpdateAsync`. For related task edits, update only the affected fields on the current row and retain the series version check. Test races between changes to color, goal, completion and title using independent connections. An outcome equivalent to serial execution is acceptable. Losing a recorded snapshot is unacceptable.

### 3. External contracts

The following names are proposed for review. When adding fields, preserve existing parameter names, which parameters are required and the order of positional arguments.

| Interface | Change |
|---|---|
| HTTP GET /api/planner/tasks | Optional `classification` filter. Omission means All. Include the current color in each row. |
| HTTP GET /api/planner/tasks/{id} | Current color and snapshot when available. |
| HTTP PUT /api/planner/tasks/{id}/classification | Body with required `classification`. Selection is idempotent. Return 200 with the ID and saved value. |
| MCP taskitem_create, recurring_task_create | Optional `classification` string at creation. Omission preserves previous behavior. |
| MCP taskitem_set_classification | Required `id` and `classification`. Use the same application operation as PUT. |
| MCP taskitem_get, taskitem_list_items, taskitem_list_by_goal, taskitem_list_by_focus_date, recurring_task_get | Include current color in full and compact projections of active tasks, including queries by goal and focus date. Expose the ordinary task snapshot in taskitem_get. |
| MCP task_occurrence_get, task_occurrence_history | Return each completed fact's own snapshot when available. |

Return `classificationAtCompletion` and `goalIdAtCompletion` using each transport's casing conventions. When MCP omits nulls, the presence of a classification distinguishes a known completion without a goal from an older completion without a snapshot. Existing updates that omit color preserve the state. An explicit reset requires `Undecided` and an opt-out requires `Excluded`. Reject anything outside the four names, including numeric substitutes, before writing. PUT also rejects a missing or empty value.

A dedicated command modeled on `taskitem_set_important` lets Day Work support this operation without granting general edit rights. Permit explicit commands wherever importance changes are allowed. Preserve the permissions of read-only modes.

Add `taskitem_set_classification` to `TaskPlanningMcpAdapter.WriteTools` with the same scope check as `taskitem_set_important`. Global Planning creates tasks only through this agent. Following the existing rule for completion and Trash, the agent passes a color on creation or update only when the delegated objective explicitly includes the user's choice. Proposal mode forbids writes. The main assistant includes the user's stated color in the delegation and never adds its own. Use `OwnPlanner.Mcp.Tools` for the shared MCP implementation. Check registration in the web app, HTTP MCP and stdio, including the console client.

For HTTP, use the existing authorization, user initialization and write protection policy. The session determines identity. Return 401 for unauthenticated requests, 400 for an invalid color and 404 for another user's task, a missing task or a task in Trash. Allow color changes in archived lists because a color is a label and does not resume work. In MCP, use the existing `error` response without revealing the owner. Preserve list read rules, including access to archived lists. Check logs and exports for leaks.

### 4. Tasks

Extend `PlannerTaskQuery`, validation and the SQL projection in `PlannerReadStore`. Filter before Count and pagination. Filtering a single returned page in the browser would yield incomplete totals. Include the parameter in the URL in `PlannerPage.tsx` and reset the offset when the filter changes. Keep one row per series.

Add a shared indicator with an MUI menu for rows and cards. Make names accessible to keyboard and screen reader users and use the English UI labels from the state table. Omit the snapshot from the V1.1 card. V1.3 covers viewing history. Opening the menu must leave the row inactive. Prevent duplicate submissions while a request is pending and retain the confirmed value on failure. After success, refresh the list and any open card. If the last page becomes empty, move to a valid offset. Prevent older responses from overwriting newer results.

## Risks / Trade-offs

- Late recording can lose context. Store the time of work separately from the occurrence date and test late recording and retries.
- Task color could be confused with list styling, the star or completion status. Provide a separate labeled control and test it on a narrow screen.
- Future reports could diverge from recorded data. Check snapshots through detail responses starting in V1.1. V1.3 statistics will read snapshots while the Tasks filter continues to use current values.
- A goal may become inaccessible or be deleted. Keep the saved ID without cascading updates. Future aggregation must distinguish an inaccessible goal from the absence of a link.

## Migration Plan

1. Extend the `AppDbContext` configuration. Default the current classification to 0. Add two nullable snapshot columns to each of `TaskItems` and `TaskOccurrenceFacts`. Preserve keys, status constraints and the series relationship.
2. Generate the migration only with `dotnet ef migrations add AddTaskColors --project OwnPlanner.Infrastructure --context AppDbContext`. Check the SQL, model, fresh and upgraded databases, export and repeated initialization. Leave the central `AuthDbContext` unchanged.
3. Before upgrading, take consistent backups of user databases. Coordinate deployment across all clients that write data and prevent writes from the old server during the transition. Use standard per-user initialization.
4. To roll back, stop writes, preserve the current state and restore verified backups alongside the previous version. A schema downgrade drops the new fields. Restoring a backup loses subsequent writes. Agree on recovery of those writes before restoring service.
