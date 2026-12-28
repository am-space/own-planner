# Documenting existing OwnPlanner behavior in OpenSpec

**Status:** Backlog

## Outcome

For each shipped feature, readers can find its rules in `openspec/specs/<capability>/spec.md`,
observable scenarios and verification evidence. A requirement ID leads to the relevant UI
actions, HTTP operations, MCP tools and tests. When changing a feature, the author opens
that section and describes only the changes in behavior.

This plan sets the order of work. Create a separate change for each part using the
[OpenSpec workflow](../openspec.md). Keep requirements, decisions, tasks and verification
results in that change. Preserve existing ADRs, guides and release history.

## Starting point

Use [`master` after PR #117](https://github.com/am-space/own-planner/commit/6d2984518faf5eca528b4a81eef021790c9cec50)
and [its CI run](https://github.com/am-space/own-planner/actions/runs/52144082852)
as the baseline. The [task-colors specification](../../openspec/specs/task-colors/spec.md)
already contains 10 requirements and 30 scenarios. Preserve its IDs and scope. In particular,
`TASK-COLOR-09` continues to own the completion snapshot rule even when task lifecycle
requirements reference it.

Four [CI exports](../testing.md#api-contract-artifacts) provide the initial inventory.

| Source | What to check at this revision |
|---|---|
| `frontend-map.json` | 11 screens and 3 redirects. Include actions, dialogs and states within each screen. |
| `openapi.json` | 44 operations on 40 paths. Count each method and path pair once. Track the five diagnostic operations under `/api/TestException/*` separately from product operations. |
| `mcp-tools.json` | 75 tools. Inspect the implementation and tests for results, errors, permissions and side effects. |
| `traceability.json` | All 10 requirements have test links and three have React annotations. The 92 test line references can point to the same scenario more than once. |

Manually add behavior missing from these inventories. Examples include Telegram and
console commands, background reminders, usage limits, user isolation, chat mode permissions,
local day boundaries and repeated commands. A tool's presence in the catalog alone
does not authorize the assistant to call it.

The baseline excludes [V1.2 color suggestions](https://github.com/am-space/own-planner/issues/115),
[V1.3 historical analytics](task-color-analytics-plan.md) and [V2 goal types](goal-types-plan.md).
If a new feature has already reached `master` by the start of a stage, review its
specification first and document any remaining gaps.

## Sequence

Each stage consists of several small PRs. Each PR covers one verifiable part.
The capability names below are provisional. Define each shared rule in one place
and reference it from the other sections.

| Stage | Proposed OpenSpec capabilities | What reviewers should be able to verify |
|---|---|---|
| 1. Ordinary tasks and workspace | `task-lifecycle`, `planner-workspace`, `task-trash`, `lists-and-contexts` | Creation and partial updates, completion and reopening, focus dates, deadlines and importance. List and card views, search, filters, pagination, links and mobile navigation. Inbox, contexts and list archiving. Trash, restoration and permanent deletion. |
| 2. Access and user data | `account-access`, `account-data`, `mcp-access`, `usage-limits` | Registration, sign-in, sign-out, sessions, email and password reset. Data isolation, statistics, quotas, export and account deletion. Token creation and revocation, access boundaries across HTTP, stdio and the in-process adapter. |
| 3. Goals and notes | `goals`, `goal-links`, `notes` | Goal states, pausing and resuming, horizon and metrics. Linking and unlinking tasks and notes, confirming suggested links. Note lists, pinning, moving, search and deletion. |
| 4. Calendar and recurrence | `user-calendar`, `recurring-tasks`, `task-occurrences`, `planning-work` | Time zone, start of week, UTC fallback when settings are absent and clock changes. Series rules, schedule replacement, skips and resumption. Completing a specific date, history and combined counts of tasks and occurrences. |
| 5. Chat and planning | `chat-session`, `chat-permissions`, `planning-reports`, `delegated-planning` | Conversation history and clearing, suggestions, formatting and errors. Permissions and confirmations for General, Day Work, Week Planning, Global Planning, System Analysis and Reflection. Search and delegation, summary sources and limits, comparison of planned and actual dates. |
| 6. Weekly review and channels | `weekly-review`, `review-reminders`, `telegram`, `console-chat` | Week selection, fixed review membership, carryover and protection against stale actions. Completion, skipping, deferral and reminder delivery. Telegram linking and disconnection, duplicate updates, console commands and channel differences. |

Check user isolation from the first PR. Stage 2 consolidates the shared rules.
Calendar and recurrence come before reports and weekly review so we can agree once
on what counts as work within a period. If a new change touches an undocumented
area, move that area forward and describe the previous and new behavior separately.

### Checking inventory coverage

Count each operation once under its primary capability for inventory purposes.
In the matrix, a single operation can have several IDs. The figures below capture
the starting point. Recalculate them when contracts change.

| Area | Screens | HTTP | MCP | Counting scope |
|---|---:|---:|---:|---|
| Task color already covered | 0 | 1 | 1 | Changing a task's classification. Stage 1 counts the Tasks screen. |
| 1 | 2 | 6 | 25 | Tasks, Trash, task reads, Trash operations and `filter-options`. The `context_*`, `tasklist_*` and `taskitem_*` families excluding classification and two goal operations. |
| 2 | 5 | 13 | 0 | Four authentication screens and Settings. Auth and Account operations. Check MCP access across the catalog. |
| 3 | 2 | 4 | 23 | Goals and Notes. The `goal_*`, `noteitem_*` and `notelist_*` families plus `taskitem_link_goal` and `taskitem_list_by_goal`. |
| 4 | 0 | 0 | 13 | `calendar_period_get`, `datetime_get_current`, `planning_work_query`, `recurring_task_*` and `task_occurrence_*`. These use screens and HTTP operations already counted. |
| 5 | 1 | 6 | 6 | Chat, five `*_report_get` tools and `general_attention_get`. |
| 6 | 1 | 9 | 7 | Weekly Review, review and Telegram HTTP operations, `weekly_review_*`. Settings and chat are already counted. |
| Diagnostics | 0 | 5 | 0 | TestException. Check its purpose and actual accessibility separately. |
| **Total** | **11** | **44** | **75** | Check the three redirects alongside navigation in stage 1. |

## First PR after plan approval

**Done.** The result is the [task lifecycle specification](../../openspec/specs/task-lifecycle/spec.md).
The [archived change](../../openspec/changes/archive/2026-12-28-baseline-task-lifecycle/verification.md)
holds the evidence and the open discrepancies. The description below is the original scope.

The proposed change is `baseline-task-lifecycle`. Start with an ordinary task in an existing
list. Create and edit it through MCP, inspect it in Tasks, complete it and reopen it.
The list, permissions and goal serve as scenario preconditions. The full rules for Trash,
recurrence, reporting and navigation belong in their own sections.

| Scenario to review with the author | Where to find evidence |
|---|---|
| Create a task in an accessible list, find it in the results and open its card. Check an empty title and an inaccessible list. | [Task service](../../OwnPlanner.Application/Tasks/TaskItemService.cs), [model tests](../../OwnPlanner.Domain.Tests/Tasks/TaskItemTests.cs), [Planner](../planner-workspace.md) |
| Change only the title. Then explicitly clear the deadline and check the focus date, importance, goal and color. Compare an omitted field, an explicit clear and an invalid date. | [MCP tests](../../OwnPlanner.Mcp.Tools.Tests/TaskItemToolsTests.cs), [deadline rules](../ai-integration.md#clearing-task-deadlines), `TASK-COLOR-03` |
| Complete a task twice, reopen it and complete it again. Check the completion timestamp and the existing snapshot rule. | `Complete_Then_Reopen_Idempotent`, `TASK-COLOR-09`, [persistence tests](../../OwnPlanner.Infrastructure.Tests/Tasks/TaskColorOperationTests.cs) |
| Try to read or change another user's task. Verify that no information leaks and the owner's data stays unchanged. | [Browser isolation](../../OwnPlanner.E2E.Tests/TenantIsolationE2eTests.cs), [MCP over HTTP and stdio](../../OwnPlanner.E2E.Tests/McpTransportE2eTests.cs) |

One example for discussion with the author is `TASK-LIFE-01`, “Repeated completion of an
ordinary task.” If the task was completed at T1 and the user repeats the command at T2,
reading the task still returns T1 as the completion time. For the same action, verify
preservation of the color and goal link under `TASK-COLOR-09`. One action can provide
evidence for two independent requirements.

The first PR delivers the agreed `openspec/specs/task-lifecycle/spec.md`, links from code
and tests, verified matrix entries, the archived change and a list of open discrepancies.
Use the results to adjust the size of subsequent PRs.

## Workflow for each PR

1. **Record the baseline.** Record the current `master` SHA and a link to its
   `api-contracts` artifact. Select the user operation, channels, related requirements
   and known limitations. Start with `openspec-explore` and check work in progress.
2. **Reconstruct behavior.** Follow the user journey with isolated data. Compare code
   and tests with guides and ADRs. Check success, empty results, rejection, boundaries,
   retries and another user's access where applicable. For AI, document available
   actions, inputs and verifiable effects. Distinguish guarantees tested with a scripted
   adapter from observations of live model responses.
3. **Resolve discrepancies.** Record the observation, reproduction steps, source and
   author's decision in the change. Where coverage is missing, add a test of current
   behavior. Raise questionable behavior for discussion. Track confirmed defects and
   desired improvements separately. Keep errors out of normative requirements.
4. **Agree on the wording.** Use `openspec-propose` to prepare the capability's purpose,
   stable IDs, requirements and scenarios with observable outcomes. For an existing
   capability, describe only additions or clarifications. Obtain the author's approval
   before changing code.
5. **Link and verify.** Add [ID references](../openspec.md#requirement-traceability)
   only where the rule is implemented. Check comments and tests and compare contracts
   before and after the change. Preserve names, schemas, permissions and the meaning
   of MCP descriptions visible to the model. Run focused tests and `openspec-verify-change`.
6. **Publish.** Run `openspec validate --all --strict` before and after syncing and
   archiving in the same PR. After syncing, run `./scripts/verify.sh --all` and
   compare all four JSON files. The matrix reads only current specifications. Before
   syncing, new IDs may appear in `unresolved`. Update guide and index links.

Keep a short table in each change's verification materials. Include the requirement ID,
scenario, applicable channels, test or manual steps, result and a link to any open
question in each row. Store it with the change, following the
[task color verification example](../../openspec/changes/archive/2026-12-26-add-task-colors/verification.md).

### When a stage is complete

- Each approved requirement has a scenario, evidence and a link to its verification.
  Manual checks include conditions and outcomes. Verification notes explain whether
  a missing matrix link reflects an inapplicable channel or a missing annotation.
- Every screen, operation and tool in scope has IDs or a reason for exclusion.
  Review `unassigned` and `unresolved`, including changes since the baseline.
  Resolve unexplained references and ensure every new requirement has approval.
- The PR summary identifies the capability, key scenarios, evidence, exclusions and
  deferred questions. At the end of the program, compare the entire inventory with
  the latest `master` again, including background processes and channels without screens.

## Reference materials

- [Architecture](../architecture-layers.md), [user data](../database-schema.md),
  [ADRs](../README.md#architecture-decision-records) and [testing](../testing.md).
- [Calendar](../user-calendar.md), [recurrence](../recurring-tasks.md) and
  [the existing recurrence verification map](../recurring-tasks-verification.md).
- [Chat and permissions](../ai-integration.md), [General](../general-attention.md),
  [Day Work](../day-work.md), [Weekly Review](../weekly-review.md) and [Telegram](../telegram-integration.md).
