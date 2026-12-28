# Design

## Context

HTTP MCP, stdio and in-process chat all call `CreateTask` in `OwnPlanner.Mcp.Tools/TaskItemTools.cs`, which calls `TaskItemService.CreateAsync` in `OwnPlanner.Application`. The service loads the list but checks only that it exists. `RecurringTaskManagement.CreateAsync` rejects both missing and archived lists with `Available task list not found.`

## Goals / Non-Goals

**Goals:**

- Every way to create an ordinary task follows the same rule.

**Non-Goals:**

- Changing any other action on tasks in archived lists.

## Decisions

### 1. Check in the application service

The service already loads the list, so the check needs no extra query and covers all three channels. A check in the tool handler would leave the service open to other callers.

### 2. Say that the list is archived

The error is `TaskList <id> is archived`, next to the existing `TaskList <id> not found`. The recurring wording does not tell the user whether the ID is wrong or the list is archived. The new error reveals nothing about other users: the list is looked up in the signed-in user's own database, so another user's archived list is simply missing.

The error does not suggest unarchiving, because the assistant could then change a list without being asked.

### 3. Reuse the existing exception type

The service throws `KeyNotFoundException`, as recurring creation does for an archived list. The tool handler already returns its message as `{ "error": ... }`. A different type would need a wider `catch`, which could expose unrelated internal errors.

### 4. Add a new requirement

TASK-LIFE-02 already speaks only of active lists, and TASK-LIFE-03 of lists that do not exist. Both stay true, so the archived case gets its own ID.

## Risks / Trade-offs

- [An external client creates tasks in archived lists on purpose] → The error names the cause, and the PR and release notes describe the change.
- [A list is archived at the same moment as a task is created in it] → The task may still be saved, as with recurring series today. It can be read and moved as before. A database lock for this rare case is not worth it.
- [A request has both an invalid deadline and an archived list] → The deadline is checked first, so the user may need two corrections. Nothing is saved in either case.
