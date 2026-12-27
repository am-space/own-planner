# Tasks

## 1. Acceptance before implementation

- [x] 1.1 Review the [written scenarios](specs/task-colors/spec.md) and V1.1 scope with the author. For each ID, check the inputs, action and expected result without reading code. Record agreed changes in the specification.
- [x] 1.2 Confirm the change has no unresolved questions and run `openspec validate add-task-colors --strict`. Begin coding after approval and successful validation.

## 2. Model and data

- [x] 2.1 Implement the four states, explicit selection and inheritance when setting up or changing a series. Cover TASK-COLOR-01, TASK-COLOR-03 and TASK-COLOR-08 in TaskItemTests and RecurringTaskItemTests, including explicit opt-out, Replace and Resume.
- [x] 2.2 Add snapshots to ordinary tasks and occurrence facts. Check TASK-COLOR-09 and TASK-COLOR-10 in Domain.Tests for repeated completion, reopening, administrative closure and invalid combinations of status and snapshot.
- [x] 2.3 Update the TaskItems and TaskOccurrenceFacts mappings, including fact reads and writes. Generate the AppDbContext migration using the CLI per the [design](design.md). For TASK-COLOR-01 and TASK-COLOR-11, use Infrastructure.Tests to check a fresh database, an upgrade with older completions, repeated initialization and an unchanged AuthDbContext.
- [x] 2.4 Document storage and rollback in docs/database-schema.md. Check fields and constraints against generated SQL. For TASK-COLOR-12, verify user export and data ownership across two users.

## 3. Operations and reads

- [x] 3.1 Extend application contracts, DTOs, XML documentation and operations for task creation and color selection. Verify TASK-COLOR-02, TASK-COLOR-03 and TASK-COLOR-12 in TaskItemServiceTests and TaskItemRepositoryTests, including missing tasks, Trash, archived lists and legacy requests. Confirm that selecting a color preserves `UpdatedAt` and result order.
- [x] 3.2 Keep updates to an ordinary task and its snapshot consistent. For TASK-COLOR-03 and TASK-COLOR-09, test completion, reopening and concurrent title, goal and color changes through independent SQLite connections.
- [x] 3.3 Extend the shared occurrence completion path and history. For TASK-COLOR-08 and TASK-COLOR-10, check two dates, retries, series changes, correction of a skipped occurrence and completion from Weekly Review in Application.Tests and Infrastructure.Tests. For TASK-COLOR-03, verify that an ordinary task can be completed from an open review after a color change. For a series, verify rejection of a stale `guardToken` and success after refresh. Compare docs/recurring-tasks.md with the results.
- [x] 3.4 Add the filter and list and card projections before counting and pagination. Check TASK-COLOR-04 and TASK-COLOR-08 in PlannerReadServiceTests and PlannerReadStoreTests with combined filters, an empty page, 26 matches and one row per series.

## 4. HTTP, MCP and chat

- [x] 4.1 Extend PlannerController and add a protected color update. For TASK-COLOR-04, TASK-COLOR-07, TASK-COLOR-09 and TASK-COLOR-12, check 200/400/401/404 responses, two sessions, snapshot reads and compatibility with existing GET requests in Web.Server.Tests.
- [x] 4.2 Extend shared MCP tools, compact responses and history reads. For TASK-COLOR-02, TASK-COLOR-08, TASK-COLOR-09, TASK-COLOR-10 and TASK-COLOR-11, check schemas, string values, missing historical data and error handling in Mcp.Tools.Tests. Compare in-process, HTTP MCP and stdio behavior. Build the console and both hosts.
- [x] 4.3 Enable the explicit command in permitted modes. For TASK-COLOR-01, TASK-COLOR-02 and TASK-COLOR-12, use deterministic conversations to check quick capture, selection without a goal, discussion without writes and mode restrictions. Verify that delegated planning passes an explicit color, defaults to Undecided when omitted and rejects writes in proposal mode or outside the permitted scope. Update ModePermissionSnapshotTests. Compare docs/ai-integration.md with actual schemas and permissions.

## 5. Tasks interface

- [x] 5.1 Update types, the API client, the filter and the URL. For TASK-COLOR-04, verify deep links, filter changes, the last page and separate results for the two states without a color in PlannerWorkspaceE2eTests.
- [x] 5.2 Integrate the shared indicator into rows and cards. For TASK-COLOR-07, check mouse, touch, keyboard, the labels Undecided, Green, Red and Not classified, a narrow screen, dismissal without saving, errors and result refresh. Run `./scripts/verify.sh --frontend`.
- [x] 5.3 Clarify editing boundaries in docs/planner-workspace.md. Follow the instructions to change color in both places and verify that other fields remain unchanged.

## 6. End-to-end verification

- [x] 6.1 Use two users to verify creation through MCP, editing in Tasks, completion, goal changes and snapshot reads through another transport. Attach results for TASK-COLOR-02, TASK-COLOR-03, TASK-COLOR-09, TASK-COLOR-10 and TASK-COLOR-12, including denial of access to the second user.
- [x] 6.2 Prepare an ADR for the long-term snapshot decision and update docs/README.md. Compare the decision with the actual migration and completion paths, check links and run `git diff --check`.
- [x] 6.3 Run `./scripts/setup.sh` and `./scripts/verify.sh --all`. Verify the change with `openspec-verify-change` and `openspec validate --all --strict`. Identify a test or manual evidence for each ID and record remaining limitations.

## Workflow follow-up

- After verification, sync task-colors and archive the change in the implementation PR. Set the ADR status to Accepted for merge.
- Replace links to the change in the index and backlog with links to the current specification. Check links within the archive and repeat strict validation.
