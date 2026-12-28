# Tasks

Start section 2 only after the owner approves the scenarios and asks to apply the change.

## 1. Review

- [ ] 1.1 The owner reviews the [scenarios](specs/task-lifecycle/spec.md) and decides D1–D3 in [verification.md](verification.md#discrepancies-for-the-owner). Only the owner may mark this item complete.
- [ ] 1.2 Record the decisions, remove every `NEEDS CLARIFICATION` marker, and check for changes in `origin/master` since the baseline revision. Verify with `openspec validate --all --strict`.

## 2. Missing tests for approved behavior

Each case starts with a new user and checks the result with a fresh read. Add the requirement ID beside the test.

- [ ] 2.1 TASK-LIFE-01, TASK-LIFE-08 (SQLite). Complete a full task, repeat, reopen, repeat, complete again. Expect the first time to survive the repeat, no update time change on either repeat, no completion time after reopening, and a later time after the last completion.
- [ ] 2.2 TASK-LIFE-03 (MCP transports). Create with `""`, `"   "`, a random list ID and another user's list ID. Expect four failures and unchanged task counts for both users. For the two list errors, check that each repeats the requested ID, replace only that ID, and expect the rest to be equal.
- [ ] 2.3 TASK-LIFE-04 (SQLite). On a task with every detail set, change only the title, then importance on and off, then the description to blank, then send only the ID. Expect only the named detail and the update time to differ, and nothing at all to differ in the last case. Repeat the title change on a completed task.
- [ ] 2.4 TASK-LIFE-05, TASK-LIFE-06 (SQLite through the tool). Send a blank title with a new description and `clearDueAt`, then a new title with `invalid`, `2026-02-30` and `"   "`. Expect a failure and an unchanged task each time. Then send a new title with `""`. Expect the new title and the same deadline.
- [ ] 2.5 TASK-LIFE-07 (SQLite, browser). Set, replace and clear the focus date on a task with a deadline. Expect an unchanged deadline. Expect the card to show 5 October in browsers set to UTC, Warsaw and Los Angeles.
- [ ] 2.6 TASK-LIFE-09 (HTTP MCP, in-process, stdio). As a second user, read the owner's completed task, change its title, deadline, focus date and importance, complete it and reopen it. Send the same requests with a random ID. Check that each ID repeated in a response is the requested one, replace only that ID, and expect the rest to be equal. Expect an unchanged task for the owner.
- [ ] 2.7 TASK-LIFE-01, TASK-LIFE-02 (MCP, browser). Create one task with only a title and list, and one with every optional detail and spaces around the title and description. Expect a fresh read to show no extra details for the first and the trimmed text, deadline and goal for the second. Expect the row to show the title and list, and the card to add the description and the status Open. Then complete the task through MCP, open its card from the Completed view and expect the status Completed.

## 3. Traceability and documentation

- [ ] 3.1 Add IDs to the existing tests listed in [verification.md](verification.md#scenario-evidence), covering TASK-LIFE-05 and the covered parts of the others. Verify each cited test checks the scenario.
- [ ] 3.2 Add ID tokens to the locations in [design.md](design.md#4-where-ids-go-after-approval). Verify that tool names, schemas and the preceding description text are unchanged.
- [ ] 3.3 Link the current spec from `docs/README.md`, `docs/planner-workspace.md` and the deadline section of `docs/ai-integration.md`. Verify the links and run `git diff --check`.

## 4. Verification

- [ ] 4.1 Update `verification.md` with the final tests, then run `./scripts/setup.sh`, `./scripts/verify.sh --all` and the `openspec-verify-change` check for TASK-LIFE-01 to TASK-LIFE-09.
- [ ] 4.2 Compare the four exports with the baseline. Expect only the added ID tokens and trace links, and explain anything else in the PR.

## Workflow follow-up

- Sync `task-lifecycle`, archive the change and repeat strict validation in the same PR.
- Rebuild the traceability map after the sync and check that no `TASK-LIFE` ID is in `unresolved`.
- Mark the slice as done in the retrospective plan and change the PR reference to close issue #119.
