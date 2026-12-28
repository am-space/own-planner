# Tasks

Start section 2 only after the owner approves the scenarios and asks to apply the change.

## 1. Review

- [x] 1.1 The owner approves the [scenarios](specs/task-lifecycle/spec.md). Approved on 2026-12-28.

## 2. Reject creation in archived lists

- [x] 2.1 TASK-LIFE-11 (service tests). In `TaskItemServiceTests`, create in an archived list and expect `TaskList <id> is archived` and no saved task. Confirm that the test fails before the fix.
- [x] 2.2 TASK-LIFE-11 (saved data). In `TaskLifecycleTests`, archive a list that holds a task with details. Expect the task to be unchanged, a new task to be rejected, and a title change and completion to work. Unarchive the list, repeat the creation and expect one new task.
- [x] 2.3 TASK-LIFE-11 (HTTP MCP, stdio, in-process). On each channel, cover all five scenarios through the tools, including Inbox and another user's archived list. Expect the same error everywhere and unchanged task counts after a rejection. Confirm that the archived case fails before the fix.
- [x] 2.4 TASK-LIFE-11. Add the check to `TaskItemService.CreateAsync` and document it on `ITaskItemService`. In the `taskitem_create` description, say that the list must be active and append `[TASK-LIFE-11]`. Verify that 2.1 to 2.3 and the existing creation tests pass.
- [x] 2.5 Describe the rule in `docs/ai-integration.md` and link TASK-LIFE-11. Verify the link.

## 3. Verification

- [x] 3.1 Run `./scripts/setup.sh`, `./scripts/verify.sh --all`, `openspec validate --all --strict` and the `openspec-verify-change` check. Record evidence for each scenario in `verification.md`.
- [x] 3.2 Compare `mcp-tools.json` with `master`. Expect only the `taskitem_create` description to change.

## Workflow follow-up

- Sync `task-lifecycle`, archive the change and repeat strict validation in the same PR.
- Check that TASK-LIFE-11 has MCP and test links in the traceability map and is not in `unresolved`.
- Describe the breaking result for external MCP clients in the PR.
