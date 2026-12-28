# Tasks

Start section 2 only after the owner approves the scenarios and asks to apply the change.

## 1. Review

- [ ] 1.1 The owner approves the [scenarios](specs/task-lifecycle/spec.md). Record the approval here.

## 2. Reject invalid deadlines on creation

- [ ] 2.1 TASK-LIFE-10 (tool tests). Replace `CreateTask_InvalidDeadline_PreservesLegacyCreationWithoutDeadline`. Create with `invalid`, `2026-02-30` and `"   "`: expect `Invalid date format for dueAt` and no service call. Create with no deadline, null and `""`: expect creation without a deadline. Confirm that the invalid cases fail before the fix.
- [ ] 2.2 TASK-LIFE-10. Make creation and update share one helper for reading `dueAt`, and append `[TASK-LIFE-10]` to the `taskitem_create` description. Verify that 2.1 and the existing update, offset and culture tests pass.
- [ ] 2.3 TASK-LIFE-10 (HTTP MCP, stdio, in-process). On each channel, create with every invalid value and expect the same error and an unchanged task count. Then create with `""` and with both valid deadlines from the scenario, and check fresh reads. Repeat a rejected request with a valid deadline and expect one task.
- [ ] 2.4 Update the deadline section of `docs/ai-integration.md` to cover creation and link TASK-LIFE-10. Verify the link.

## 3. Verification

- [ ] 3.1 Run `./scripts/setup.sh`, `./scripts/verify.sh --all`, `openspec validate --all --strict` and the `openspec-verify-change` check. Record evidence for each scenario in `verification.md`.
- [ ] 3.2 Compare `mcp-tools.json` with `master`. Expect only the new ID in the `taskitem_create` description.

## Workflow follow-up

- Sync `task-lifecycle`, archive the change and repeat strict validation in the same PR.
- Check that TASK-LIFE-10 has MCP and test links in the traceability map and is not in `unresolved`.
- Describe the breaking result for external MCP clients in the PR.
