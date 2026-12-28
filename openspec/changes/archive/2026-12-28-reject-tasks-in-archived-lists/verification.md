# Verification evidence

The owner approved the scenarios on 2026-12-28. The baseline is `master` at [`21adec1`](https://github.com/am-space/own-planner/commit/21adec18ad7a58ba1c422520923b765c1b56866f) and [its CI run](https://github.com/am-space/own-planner/actions/runs/52312052422).

“Channel tests” are `Http_`, `Stdio_` and `InProcess_RejectsInvalidCreation_AndKeepsTasksPrivate`. They read the saved result through HTTP MCP, stdio and the in-process adapter. “Saved data” is `ArchivedList_RejectsNewTasksUntilUnarchived_AndKeepsItsTasksUsable`.

| ID | Scenario | Tests |
|---|---|---|
| TASK-LIFE-11 | Archived list | `CreateAsync_ArchivedList_IsRejectedWithoutSaving`, saved data, channel tests |
| TASK-LIFE-11 | After unarchiving | Saved data, channel tests |
| TASK-LIFE-11 | Other lists stay available | Channel tests |
| TASK-LIFE-11 | Tasks already in the list | Saved data, channel tests |
| TASK-LIFE-11 | Another user's archived list | Channel tests |

- Without the fix, all five tests failed because the archived list accepted the task. They pass with it.
- `./scripts/setup.sh`, the frontend checks and all 1,454 backend tests passed.
- In the `./scripts/verify.sh --all` run on the final code, 50 of 51 browser and transport tests passed. `TaskWorkspace_PagesThroughTheCompleteMatchingCollection` failed. A repeat of the whole suite with `./scripts/verify.sh --e2e` passed all 51.
- That test does not use archived lists. It also failed once during #122, before any code change. The likely cause is that it clicks “Next” while the filtered list is still loading; this was not reproduced.
- `mcp-tools.json` differs from the export without the fix only in the `taskitem_create` description. `frontend-map.json` is identical. No HTTP API or frontend code changed.
- TASK-LIFE-11 is linked to its MCP tool and tests, and `unresolved` is empty.
- The implementation follows the design. No language model took part in the tests.
