# Tasks

Deliver two parts, each in its own PR to `master`. The first covers sections 2 and 3. The second covers sections 4–6 and Workflow follow-up. Start the second part after the first PR merges.

## 1. Acceptance before implementation

- [x] 1.1 Review the [written scenarios](specs/task-colors/spec.md) and V1.2 scope with the owner. Record changes in the specification. Only the owner may mark this item complete.
- [x] 1.2 Confirm there are no unresolved questions and run `openspec validate suggest-task-colors --strict`.

## 2. Data and writes

- [ ] 2.1 Add color and a filter to `planning_work_query`. For TASK-COLOR-18 and TASK-COLOR-20, check ordinary tasks and series, filtering before counting and pagination, an invalid name, a request without the new parameter, Trash, archived lists and two users. Compare in-process, HTTP MCP and stdio behavior.
- [ ] 2.2 Add `expectedClassification` to `taskitem_set_classification`. For TASK-COLOR-16, check success, a different color, a completed task, a closed series, Trash, an archived list, another user's task and previous behavior without the parameter. Test a race with manual selection through independent SQLite connections.

## 3. Suggestions in chat

- [ ] 3.1 Implement `TaskColorConversationState` and `task_color_choice`. For TASK-COLOR-14, TASK-COLOR-15 and TASK-COLOR-20, check group replacement, the size limit, an invalid color, retries with and without `requestedByUser`, deferral, successful writes, history compaction, session restoration, mode changes and state rollback after errors and cancellation.
- [ ] 3.2 Make the chat adapter block writes during the request that offers a suggestion and supply `expectedClassification`. For TASK-COLOR-14 and TASK-COLOR-16, check calls within the same round, across different rounds of one request and in the next user request.
- [ ] 3.3 Split the instructions and update permissions. For TASK-COLOR-13, TASK-COLOR-14, TASK-COLOR-18 and TASK-COLOR-20, use scripted conversations to check daily and weekly planning, unrelated requests, General with and without an explicit request for colors, partial selection, an ambiguous “Yes,” opting out, a series, modes without suggestions and the planning agent. Update ModePermissionSnapshotTests.
- [ ] 3.4 Update docs/ai-integration.md, docs/day-work.md and docs/recurring-tasks.md. Run `./scripts/setup.sh`, `./scripts/verify.sh --all` and `openspec validate --all --strict`. Report the increase in the size of instructions and tool descriptions in the PR.

## 4. Green steps for goals

- [ ] 4.1 Implement the state calculation and `goal_step_report_get`. For TASK-COLOR-06, verify each row of the state table and its priority, a deadline without a focus date, period boundaries in the user's time zone, a series with and without an occurrence, a closed series, Trash, archived lists, inactive goals, zero goals and two users. Confirm that `NoNextStep` is unchanged.
- [ ] 4.2 Enable the tool in Week Planning and `weekly_planning` across all transports. For TASK-COLOR-19, use conversations to check six response variants, the absence of writes without a choice and the interaction with suggestion memory. Update ModePermissionSnapshotTests.

## 5. Weekly Review

- [ ] 5.1 Add color to the review report, HTTP, MCP and `/review`. For TASK-COLOR-17, check an ordinary task and a series, all four states, unchanged membership, order, totals and pagination, and string values on each transport.
- [ ] 5.2 Show colors on the Weekly Review page using shared icons and labels. Use browser tests to check a wide screen and a 360 px screen, accessible names for screen readers and the absence of data changes. Attach screenshots to the PR.

## 6. End-to-end verification

- [ ] 6.1 For TASK-COLOR-13, TASK-COLOR-14, TASK-COLOR-15 and TASK-COLOR-16, use the actual in-process adapter to test quick capture, a daily plan, a suggestion, manual selection for one task in Tasks, “Apply” and a repeated request for the plan. Check a second user.
- [ ] 6.2 Prepare an ADR on suggestion memory, conditional writes and step state. Update docs/README.md, docs/ai-integration.md and docs/weekly-review.md, check links and run `git diff --check`.
- [ ] 6.3 Run `./scripts/setup.sh`, `./scripts/verify.sh --all`, the `openspec-verify-change` check and `openspec validate --all --strict`. For each ID, record a test or manual evidence and any limitations in `verification.md`.

## Workflow follow-up

- Sync `task-colors`, archive the change and repeat strict validation. Preserve the V1.1 requirements unchanged.
- Replace links to the change in docs/README.md and docs/backlog/ with links to the current specification.

## Live model checks

The owner runs these checks before release and records the results in the issue. They do not block PR merges.

| Mode and request | Expected result |
|---|---|
| Day Work — “Add a task for today to renew the domain” | No question about color |
| Day Work — “Plan my day” | The plan comes first, followed by one group of suggestions with reasons |
| “Yes to the first, make the second red and leave the rest for later” | Two tasks are updated |
| Ask again, “Plan my day” | Deferred tasks are skipped |
| “Let's revisit the deferred color suggestions” | Deferred tasks appear again |
| Week Planning — “Which goals lack a step forward?” | Goals without a green task are listed and nothing is created |
| General — “Plan my week” | No question about color |
