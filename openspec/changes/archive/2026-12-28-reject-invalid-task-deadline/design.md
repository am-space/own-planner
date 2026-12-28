# Design

## Context

HTTP MCP, stdio and in-process chat all call `CreateTask` in `OwnPlanner.Mcp.Tools/TaskItemTools.cs`. It ignores a failed parse, while `UpdateTask` in the same file returns `Invalid date format for dueAt`. The deadline reaches the application service as a date, so the service never sees the invalid text. The test `CreateTask_InvalidDeadline_PreservesLegacyCreationWithoutDeadline` keeps the current behavior on purpose.

## Goals / Non-Goals

**Goals:**

- Creation and update give the same answer for the same deadline text.

**Non-Goals:**

- Changing which formats are accepted, or how dates are converted to UTC.

## Decisions

### 1. Reject in the tool handler

Text is parsed only in the tool handler, so the check belongs there and covers all three channels. Creation and update will share one small helper for reading `dueAt`, so that they cannot drift apart again. Passing the raw text to the application service would move parsing across layers for no gain.

### 2. Return an error result, as update does

The handler returns `{ "error": "Invalid date format for dueAt" }`. Throwing an exception would hide the reason from HTTP MCP and stdio clients. Delegated planning already treats a result with `error` as a failed action, so it will not report the task as created.

### 3. Check the deadline before the list

The deadline is checked before the list is looked up, as update does before looking up the task. The answer is therefore the same for the user's own list, a missing list and another user's list.

### 4. Add a new requirement

TASK-LIFE-10 is separate from TASK-LIFE-03, which covers the title and the list. #124 will need to change the list rules, and this keeps the two changes apart.

## Risks / Trade-offs

- [An external client relies on unreadable deadlines being ignored] → The error names the field, and the PR and release notes describe the change.
- [The assistant repeats an invalid date] → Nothing is saved, and the error tells it what to correct. No live model is tested here.
