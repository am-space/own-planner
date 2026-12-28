# Proposal

## Why

[Issue #123](https://github.com/am-space/own-planner/issues/123): when a task is created with a deadline that cannot be read, such as `2026-02-30`, the task is saved without a deadline and nothing says so. A user can believe that the deadline was saved. An update with the same value is already rejected.

## What Changes

- **BREAKING:** `taskitem_create` rejects an invalid, nonempty deadline with the same error as `taskitem_update`, and creates nothing. Calls that used to succeed without a deadline now fail.
- Leaving the deadline out, or sending null or an empty string, still creates a task without a deadline.
- Every deadline format accepted today is still accepted.

### Outside this change

- Deadlines in `taskitem_update`, whose behavior stays the same.
- Creation in archived lists ([#124](https://github.com/am-space/own-planner/issues/124)) and times on the task card ([#125](https://github.com/am-space/own-planner/issues/125)).
- Tasks already saved without the deadline their user sent. The lost value was not stored, so it cannot be recovered.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `task-lifecycle`: adds [TASK-LIFE-10](specs/task-lifecycle/spec.md), rejecting creation with an invalid deadline. TASK-LIFE-01 to TASK-LIFE-09 keep their wording.

## Impact

- One handler in `OwnPlanner.Mcp.Tools`, shared by HTTP MCP, stdio and in-process chat.
- Tool name, arguments and successful results stay the same. The description gains only the requirement ID.
- No database, HTTP API or frontend change.
- External MCP clients that send unreadable deadlines will start to receive an error. The PR and release notes need to say so.
