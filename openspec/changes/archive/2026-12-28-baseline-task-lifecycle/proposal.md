# Proposal

## Why

[Issue #119](https://github.com/am-space/own-planner/issues/119) asks for the first slice of the [retrospective plan](../../../../docs/backlog/openspec-retrospective-plan.md). Creating, editing, completing and reopening an ordinary task already works, but its rules are spread across code, tests and guides. A reviewed specification gives later changes a stable reference.

## What Changes

- Describe the shipped behavior of one ordinary task from creation in an active list to completion and reopening, including what a second user can read or change.
- After approval, add tests for approved behavior that has none, and link requirement IDs from code and tests.
- Product behavior, permissions, tool schemas and stored data stay the same.

The review turned up behavior that may be unintended. It is listed under [discrepancies](verification.md#discrepancies-for-the-owner) and kept out of the requirements. The owner decided on 2026-12-28 to handle D1–D3 separately.

### Outside this slice

- Filters, search, paging, ordering and navigation in Tasks (`planner-workspace`).
- Trash, restoration and permanent deletion (`task-trash`).
- Moving tasks between lists, and managing lists and contexts (`lists-and-contexts`).
- Choosing, linking and unlinking goals (`goal-links`). This slice only checks that other edits preserve an existing link.
- Creating tasks in archived lists. See [D2](verification.md#d2-a-task-can-be-created-in-an-archived-list).
- Recurring series, chat mode permissions, AI suggestions and reports.
- Task color and completion snapshots, which stay in [task-colors](../../../specs/task-colors/spec.md).

## Capabilities

### New Capabilities

- `task-lifecycle`: [creating, editing, completing and reopening an ordinary task](specs/task-lifecycle/spec.md), and its isolation between users.

### Modified Capabilities

None. `TASK-COLOR-03` and `TASK-COLOR-09` are referenced and keep their wording.

## Impact

The change adds tests, requirement IDs in tool, HTTP and frontend descriptions, and documentation links. There is no migration. The only contract differences are those IDs and a short description on `GET /api/planner/tasks/{id}`.
