# Proposal

## Why

[Issue #124](https://github.com/am-space/own-planner/issues/124): `taskitem_create` accepts the ID of an archived list. The task is saved, but reports leave out archived lists, so the new task is missing from planning and nothing says so. Creating a recurring series in an archived list is already rejected.

## What Changes

- **BREAKING:** `taskitem_create` rejects a list that is archived, says that it is archived, and creates nothing. These calls used to succeed.
- Once the list is unarchived, tasks can be created in it again.
- Creation in active lists, including Inbox, and the response for a missing list or another user's list stay the same.

### Outside this change

- Moving an existing task into an archived list with `taskitem_assign`, and restoring a task from Trash to an archived list. Both stay possible.
- Tasks already in archived lists. They are not moved, and can still be read and changed as today.
- Recurring series, including the text of their error.
- Times on the task card ([#125](https://github.com/am-space/own-planner/issues/125)).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `task-lifecycle`: adds [TASK-LIFE-11](specs/task-lifecycle/spec.md), rejecting creation in an archived list. TASK-LIFE-01 to TASK-LIFE-10 keep their wording.

## Impact

- One check in `OwnPlanner.Application`, shared by HTTP MCP, stdio and in-process chat.
- Tool name, arguments and successful results stay the same. The `taskitem_create` description says that the list must be active and gains the requirement ID.
- No database, HTTP API or frontend change.
- External MCP clients that create tasks in archived lists will start to receive an error. The PR and release notes need to say so.
