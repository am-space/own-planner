# Verification evidence

The owner approved the scenarios on 2026-12-28. The baseline is `master` at [`2442d7b`](https://github.com/am-space/own-planner/commit/2442d7b53409fc0155644e0a960639d56a9be3cd) and [its CI run](https://github.com/am-space/own-planner/actions/runs/52294036240).

“Channel tests” are `Http_`, `Stdio_` and `InProcess_RejectsInvalidCreation_AndKeepsTasksPrivate`. They read the saved result through HTTP MCP, stdio and the in-process adapter.

| ID | Scenario | Tests |
|---|---|---|
| TASK-LIFE-10 | Invalid deadline | `CreateTask_InvalidDeadline_ReturnsErrorWithoutCreating`, channel tests |
| TASK-LIFE-10 | No deadline | `CreateTask_EmptyDeadline_CreatesWithoutDeadline`, channel tests |
| TASK-LIFE-10 | Valid deadline | `TaskDeadlines_CreateAndUpdate_PreserveUtcInstant`, channel tests |
| TASK-LIFE-10 | Correcting the deadline | Channel tests |

- The three invalid cases of the tool test failed before the fix and pass after it.
- `./scripts/setup.sh` and `./scripts/verify.sh --all` passed: 1,452 backend tests and 51 browser and transport tests.
- `mcp-tools.json` differs from `master` only by `[TASK-LIFE-10]` in the `taskitem_create` description. `openapi.json` and `frontend-map.json` are identical.
- TASK-LIFE-10 is linked to its MCP tool and tests, and `unresolved` is empty.
- The implementation follows the design. No language model took part in the tests.
