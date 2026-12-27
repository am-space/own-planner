# Verification evidence

Every requirement in the [specification](specs/task-colors/spec.md) has automated test coverage. Run the full suite with `./scripts/verify.sh --all`.

| ID | Tests |
|---|---|
| TASK-COLOR-01 | `TaskItemTests`, `TaskColorPersistenceTests` (upgrading a database with existing data), `TaskClassificationConversationTests` (quick capture) |
| TASK-COLOR-02 | `TaskItemServiceTests`, `TaskClassificationToolsTests`, `TaskClassificationConversationTests`, `TaskPlanningMcpAdapterTests`, `McpTransportE2eTests`, `PlannerWorkspaceE2eTests` |
| TASK-COLOR-03 | `TaskItemTests`, `TaskColorOperationTests` (ordering, archived list, Trash, concurrent writes), `WeeklyReviewTests.Classification`, `PlannerWorkspaceE2eTests` |
| TASK-COLOR-04 | `PlannerReadServiceTests`, `PlannerReadStoreTests.Classification`, `TaskClassificationHttpTests`, `PlannerWorkspaceE2eTests` (deep link, 26 matches, last page, two states without a color) |
| TASK-COLOR-07 | `TaskClassificationHttpTests`, `PlannerWorkspaceE2eTests` (mouse, touch on a 360 px screen, keyboard, cancellation, error, resubmission, stale response) |
| TASK-COLOR-08 | `RecurringTaskItemTests`, `RecurringTaskManagementTests`, `TaskColorOperationTests`, `PlannerReadStoreTests.Classification`, `PlannerWorkspaceE2eTests` |
| TASK-COLOR-09 | `TaskItemTests`, `TaskColorOperationTests`, `TaskClassificationHttpTests`, `TaskClassificationToolsTests`, `McpTransportE2eTests`, `PlannerWorkspaceE2eTests` |
| TASK-COLOR-10 | `RecurrenceContractTests`, `RecurringTaskLifecycleTests`, `TaskColorOperationTests`, `WeeklyReviewTests.Classification`, `PlannerWorkspaceE2eTests` |
| TASK-COLOR-11 | `RecurrenceContractTests`, `TaskColorPersistenceTests`, `TaskClassificationToolsTests` |
| TASK-COLOR-12 | `TaskItemTests`, `TaskColorOperationTests`, `TaskColorPersistenceTests` (export), `TaskClassificationHttpTests`, `TaskClassificationToolsTests`, `PlannerWorkspaceE2eTests` |

The end-to-end test `ColorsAndSnapshots_AgreeAcrossMcpTasksPageAndChat_AndStayPrivateToTheOwner` creates a task and a series through HTTP MCP, changes the color in Tasks, changes the goal, reads snapshots through chat, HTTP and MCP, and verifies that a second user is denied access.

## Limitations

- Scripted conversations verified that changing a color requires an explicit command. Live model behavior was not measured.
- UI testing covered Chromium only.
