# ADR-0044: Task colors and completion snapshots

**Date:** 2026-12-26\
**Status:** Accepted\
**Deciders:** OwnPlanner maintainers

## Context

[#109](https://github.com/am-space/own-planner/issues/109) lets a user tell tasks that move toward a
result from tasks that keep what is already achieved. Later reports must describe the work as it was
when it was done, so the color and goal of a completion have to survive later recoloring, relinking
and goal deletion. Work completed before this change has no such record.

Ordinary tasks store their own completion time, while each occurrence of a series is recorded in
`TaskOccurrenceFact`. Ordinary edits used to load a task, change it and save the whole row, so a stale
edit could overwrite a newer color or an existing completion record.

Required behavior is in the [task colors specification](../../openspec/specs/task-colors/spec.md).
The original plan is in the
[archived change](../../openspec/changes/archive/2026-12-26-add-task-colors/design.md).

## Decision

### 1. Current value and snapshot are separate

`TaskItem.Classification` is a required current value: `Undecided` (0, default), `Green`, `Red` or
`Excluded` (an explicit refusal). It does not depend on a goal, importance or the list color.

A completion stores `ClassificationAtCompletion` and `GoalIdAtCompletion` on the completed record
itself: on `TaskItem` for an ordinary task, on `TaskOccurrenceFact` for one occurrence. A null
classification on completed work means no snapshot exists; a present one with a null goal means the
work had no goal. Goal IDs are soft references. Values for older work are never inferred.

`TaskItem.Complete` records the snapshot once and `Reopen` clears it. Occurrences record it in the
shared `RecurringTaskLifecycle` path used by MCP, chat and Weekly Review; retries return the original
fact. Skipped and cancelled occurrences and the administrative end of a series have no snapshot.

### 2. Recoloring is metadata, not an edit of the work

Recoloring keeps `UpdatedAt`, so list order and an open Weekly Review of an ordinary task stay valid.
On a series it advances `RecurrenceRevision`, so earlier occurrence guards and successor previews
must be refreshed. All occurrences share the series color, and a successor copies the current color
only.

### 3. Task edits change the current row

`ITaskItemRepository.MutateAsync` replaces the whole-entity task update. It reads the current row and
applies the change inside one SQLite write transaction, and EF Core saves only the changed fields.
Competing edits therefore behave as if they ran one after another and cannot restore an old color or
lose a snapshot.

### 4. One operation on every surface

`ITaskItemService.SetClassificationAsync` serves both `PUT /api/planner/tasks/{id}/classification`
and the MCP tool `taskitem_set_classification`. Contracts use exact names and reject anything else.
Existing requests without a color keep the current value. In chat the tool is allowed wherever the
importance flag can be set, and guidance tells the model to use it only on an explicit command.

### 5. Tasks page

The Tasks page filters by the current color on the server and edits this one field from a menu in the
row and in the card. It shows a value only after the server confirms it. Other task fields are still
edited through chat or MCP, which narrows the read-only rule of
[ADR-0009](0009-read-only-planner-workspace.md) without replacing it.

## Consequences

### Positive

- Later reports can use what was recorded with each completion.
- Web, MCP and chat share the same validation, ownership checks and result.
- Every ordinary task edit is safe against stale writes, not only recoloring.

### Negative / Trade-offs

- Only the latest completion of a reopened ordinary task is kept.
- An occurrence registered late records the values known at registration, not on its scheduled date.
- A wrong snapshot cannot be corrected yet; that belongs to
  [V1.3](../backlog/task-color-analytics-plan.md).
- Reverting the `AddTaskColors` migration drops colors and snapshots. See
  [the rollback notes](../database-schema.md#task-classification-and-completion-snapshots).
- The rule that only an explicit command writes a color is prompt guidance. Tests use scripted
  dialogs and do not measure a live model.

## Alternatives Considered

- **Separate completion event table** — rejected: reopening intentionally discards the previous
  result, so a second history would need its own rules without a current use.
- **Read current values in reports** — rejected: recoloring or relinking would rewrite the past.
- **Reuse the list color** — rejected: it cannot separate a postponed decision from a refusal.
- **Backfill old completions** — rejected: the original values are unknown.

## Related Files

| File | Role |
|---|---|
| `OwnPlanner.Domain/Tasks/TaskItem.cs`, `TaskClassification.cs`, `TaskOccurrenceFact.cs` | States, snapshot rules and contract names |
| `OwnPlanner.Application/Tasks/TaskItemService.cs` | Shared recolor operation and task edits |
| `OwnPlanner.Application/Tasks/Recurrence/RecurringTaskLifecycle.cs` | Occurrence snapshots |
| `OwnPlanner.Application/Chat/TaskClassificationGuidance.cs` | Explicit-command rule for chat |
| `OwnPlanner.Infrastructure/Repositories/TaskItemRepository.cs` | Atomic field-level task writes |
| `OwnPlanner.Infrastructure/Migrations/20261225183957_AddTaskColors.cs` | Columns in the per-user database |
| `OwnPlanner.Web/OwnPlanner.Web.Server/Controllers/PlannerController.cs` | Filter and recolor endpoint |
| `OwnPlanner.Web/ownplanner.web.client/src/components/TaskColorControl.tsx` | Color indicator and menu |
