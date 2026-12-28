# Verification evidence

## Baseline

| Item | Value |
|---|---|
| Revision | [`64ac679`](https://github.com/am-space/own-planner/commit/64ac67973630839019aac38c6fc224c887d1b3b6), `origin/master` on 2026-12-27 |
| CI | [Run 52180863557](https://github.com/am-space/own-planner/actions/runs/52180863557), passed |
| Exports | [`api-contracts`](https://github.com/am-space/own-planner/actions/runs/52180863557/artifacts/18005791011): 75 MCP tools, 44 HTTP operations |
| Since the issue was written | #120 and #121 were merged after `29d22cc`. They added the baseline skill and translated documents. |

## How it was checked

**Before approval.** A temporary test ran the original 28 scenarios against the baseline on 2026-12-27, using a real server, new users and temporary databases. It called the tools through HTTP MCP, stdio and the in-process adapter used by chat, and opened Tasks in Chromium. All 127 checks passed. The scenario “Empty deadline and a deadline made of spaces” was added after review and first run through stdio on 2026-12-28. The temporary tests are not in the repository.

**After approval.** The tests below are permanent. The new ones were also run against a throwaway copy with deliberately broken behavior, and each of the ten new test methods failed there. The breaks were: a repeated completion changing the update time, a focus date change dropping the deadline, a title change dropping the goal, `"   "` accepted as an empty deadline, a wrong ID in an error, the card always showing Open, and the card treating dates as UTC.

No language model took part. These results show what the tools do, not when a model chooses to call them.

## Scenario evidence

New tests are in bold. “Channels” means HTTP MCP, stdio and the in-process adapter. Other tests check the shared code behind all three.

| ID | Scenario | Tests |
|---|---|---|
| TASK-LIFE-01 | Completing a task | **`CompletingAndReopening_ChangeOnlyTheStatus_AndRepeatsChangeNothing`**; card: **`TaskCreatedThroughMcp_AppearsInTasks_AndItsCardFollowsTheCompletion`** |
| TASK-LIFE-01 | Repeating the completion | **`CompletingAndReopening_ChangeOnlyTheStatus_AndRepeatsChangeNothing`**, `Complete_Then_Reopen_Idempotent`, `CompletionSnapshotSurvivesLaterEditsAndReopeningClearsIt` |
| TASK-LIFE-02 | Title and list only | **`TaskCreatedThroughMcp_AppearsInTasks_AndItsCardFollowsTheCompletion`** |
| TASK-LIFE-02 | Optional details | **`TaskCreatedThroughMcp_AppearsInTasks_AndItsCardFollowsTheCompletion`**, `Ctor_Valid_SetsProperties`, `CreateAsync_SetsGoalId_InDto` |
| TASK-LIFE-02 | Finding the new task in Tasks | **`TaskCreatedThroughMcp_AppearsInTasks_AndItsCardFollowsTheCompletion`**, `TaskWorkspace_PreservesChatAndUrlState_WhileInspectingReadOnlyDetails` |
| TASK-LIFE-03 | Blank title | **`Http_`**, **`Stdio_`** and **`InProcess_RejectsInvalidCreation_AndKeepsTasksPrivate`** (channels), `Ctor_EmptyTitle_Throws` |
| TASK-LIFE-03 | Missing list | The same three channel tests, `CreateAsync_ThrowsKeyNotFoundException_WhenTaskListNotFound` |
| TASK-LIFE-03 | Another user's list | The same three channel tests |
| TASK-LIFE-04 | Changing only the title | **`Updates_ChangeOnlyTheRequestedDetail`**, `UpdateAsync_OnlyUpdatesProvidedFields` |
| TASK-LIFE-04 | A request without changes | **`Updates_ChangeOnlyTheRequestedDetail`** |
| TASK-LIFE-04 | Changing importance | **`Updates_ChangeOnlyTheRequestedDetail`**, `UpdateAsync_UpdatesIsImportant` |
| TASK-LIFE-04 | Clearing the description | **`Updates_ChangeOnlyTheRequestedDetail`**, `SetDescription_EmptyString_SetsToNull` |
| TASK-LIFE-04 | Editing a completed task | **`EditingACompletedTask_KeepsItsCompletion`**, `UpdateAsync_ClearDueAt_PreservesUnrelatedFields` |
| TASK-LIFE-05 | Omitted, null and empty values | `UpdateAsync_NullOrOmittedDatePreservesDeadline_AndPositionalCallerCanReplaceIt`, `UpdateTask_WithoutClearing_PreservesOrdinaryDateParsing`, **`TaskUpdate_InvalidInputSavesNothing_AndAnEmptyDeadlineCountsAsOmitted`** |
| TASK-LIFE-05 | Explicit clearing | `UpdateAsync_ClearDueAt_PreservesUnrelatedFields`, `ClearDeadline_PersistsAndRefreshesCommitmentsWithoutChangingFocus` |
| TASK-LIFE-05 | Clearing with another date in the same request | `UpdateTask_ClearDueAt_SkipsParsingAndReturnsNullDeadline`, `ClearDeadline_PersistsAndRefreshesCommitmentsWithoutChangingFocus` |
| TASK-LIFE-05 | Time zone offset and date only | `TaskDeadlines_CreateAndUpdate_PreserveUtcInstant`, `ExerciseTaskContractAsync` (HTTP and stdio, with a saved read added here), **`TaskCreatedThroughMcp_AppearsInTasks_AndItsCardFollowsTheCompletion`** (date only) |
| TASK-LIFE-06 | Invalid deadline with a valid title | **`TaskUpdate_InvalidInputSavesNothing_AndAnEmptyDeadlineCountsAsOmitted`**, `UpdateTask_InvalidDate_ReturnsErrorBeforeAnyMutation` |
| TASK-LIFE-06 | Empty deadline and a deadline made of spaces | **`TaskUpdate_InvalidInputSavesNothing_AndAnEmptyDeadlineCountsAsOmitted`**, `UpdateTask_WithoutClearing_PreservesOrdinaryDateParsing` |
| TASK-LIFE-06 | Blank title with other changes | **`TaskUpdate_InvalidInputSavesNothing_AndAnEmptyDeadlineCountsAsOmitted`**, `SetTitle_EmptyTitle_Throws` |
| TASK-LIFE-07 | Planning a day | **`FocusDate_CanBeSetReplacedAndCleared_WithoutChangingTheDeadline`**; card in three time zones: **`FocusDate_StaysTheSameDayOnTheCard_InEveryTimeZone`** |
| TASK-LIFE-07 | Focus date with an offset | `FocusDates_SetAndList_PreserveSelectedCalendarFields`, `ExerciseTaskContractAsync` (HTTP and stdio) |
| TASK-LIFE-07 | Clearing the focus date | **`FocusDate_CanBeSetReplacedAndCleared_WithoutChangingTheDeadline`**, `FocusDates_EmptyInput_ClearsFocus` |
| TASK-LIFE-07 | Invalid focus date | `FocusDates_InvalidInput_ReturnsErrorsWithoutServiceCalls` |
| TASK-LIFE-08 | Reopening | **`CompletingAndReopening_ChangeOnlyTheStatus_AndRepeatsChangeNothing`**, `CompletionSnapshotSurvivesLaterEditsAndReopeningClearsIt` |
| TASK-LIFE-08 | Repeating the reopening | **`CompletingAndReopening_ChangeOnlyTheStatus_AndRepeatsChangeNothing`** |
| TASK-LIFE-08 | Completing after reopening | **`CompletingAndReopening_ChangeOnlyTheStatus_AndRepeatsChangeNothing`** |
| TASK-LIFE-09 | Reading another user's task | The three channel tests above; Tasks HTTP API: `PlannerApi_IsolatesEveryReadSurface_AndRejectsUnauthenticatedRequests` |
| TASK-LIFE-09 | Changing another user's task | The three channel tests above, `ClearDeadline_RespectsTenantAndDelegationScopeAndProposalRestrictions` |

### Differences between channels

- For a blank title, the in-process adapter reports “Title is required”. HTTP MCP and stdio report only “An error occurred invoking 'taskitem_create'” or `'taskitem_update'` (D4).
- The in-process adapter leaves out creation and update times. For that channel, update times were compared through HTTP MCP for the same user.
- The Tasks page and its HTTP API cannot create, edit, complete or reopen a task. Those scenarios do not apply there.

## Discrepancies for the owner

None of these is part of the requirements. On 2026-12-28 the owner accepted the recommendations for D1–D3, each as separate work. D4 and D5 are still open and can wait.

### D1. An invalid deadline is silently dropped on creation

**Decision:** creation should reject an invalid, nonempty deadline. An empty string still creates a task without a deadline. Separate change.

- **Steps:** call `taskitem_create` with a title, a list and `dueAt: "2026-02-30"`, `"invalid"` or `"   "`.
- **Observed:** the task is created with no deadline and no warning. The same value in `taskitem_update` returns “Invalid date format for dueAt” and saves nothing.
- **Sources:** `CreateTask` and `UpdateTask` in `OwnPlanner.Mcp.Tools/TaskItemTools.cs`. The test `CreateTask_InvalidDeadline_PreservesLegacyCreationWithoutDeadline` keeps this on purpose as legacy behavior.
- **Recommendation:** reject invalid, nonempty deadlines in a separate change. A user can believe that a deadline was saved when it was not. An empty string should still create a task without a deadline. The review recommends the same.

### D2. A task can be created in an archived list

**Decision:** an archived list should not accept new ordinary tasks. Separate change.

- **Steps:** archive a list with `tasklist_archive`, then call `taskitem_create` with its ID.
- **Observed:** the task is created and `taskitem_list_items` returns it. By source inspection, creating a recurring series in an archived list is rejected (`RecurringTaskManagement.cs`), and reports leave out tasks in archived lists.
- **Recommendation:** reject it, in a separate change, to match recurring tasks. Otherwise the new task is missing from planning reports. The review recommends the same. TASK-LIFE-02 covers active lists only.

### D3. The card shows times in UTC as if they were local

**Decision:** fix the display in a separate issue. A date-only deadline should stay on the selected calendar day. How to tell it from an explicit midnight UTC is a design question for that issue.

- **Steps:** set a deadline of `2026-10-01T00:30:00+02:00` and open the card in a browser set to Warsaw time.
- **Observed:** the card shows 9/30/2026, although the deadline is 1 October in Warsaw. “Created” and “Updated” show the UTC clock in every time zone, one hour behind Warsaw in December.
- **Sources:** times read from the database reach the browser without a UTC marker, so `formatDate` in `PlannerPage.tsx` treats them as local. [The calendar guide](../../../../docs/user-calendar.md) defines deadlines and these times as exact moments.
- **Recommendation:** fix it in a separate issue. Adding the marker alone would show a deadline entered as `2026-10-05` as 4 October in Los Angeles, so the fix needs a rule for date-only deadlines. The review recommends keeping them on the selected calendar day. The stored value cannot show whether the user gave only a date or an explicit midnight UTC, so the fix also needs a design decision about that difference.

### D4. The reason for a rejected title is hidden from external clients

- **Observed:** see [differences between channels](#differences-between-channels).
- **Recommendation:** treat it as a later improvement. TASK-LIFE-03 and TASK-LIFE-06 stay correct either way.

### D5. Any goal ID is accepted

- **Steps:** create or update a task with a random `goalId`, or with the ID of another user's goal.
- **Observed:** the ID is saved. For a random ID, the card shows no goal. No goal data of the other user is returned.
- **Sources:** `TaskItem.GoalId` is documented in code as a reference that may be stale.
- **Recommendation:** decide it in the `goal-links` slice.

## Final verification

Run on 2026-12-28 after syncing the spec.

- `./scripts/setup.sh` and `./scripts/verify.sh --all` passed: 1,448 backend tests and 51 browser and transport tests.
- The implementation was compared with TASK-LIFE-01 to TASK-LIFE-09. Every scenario has a test. No product logic changed.

| Export | Difference from the baseline |
|---|---|
| `mcp-tools.json` | Requirement IDs at the end of seven descriptions |
| `openapi.json` | A short description with TASK-LIFE-09 on `GET /api/planner/tasks/{id}` |
| `frontend-map.json` | TASK-LIFE-02 on `TaskBrowser`, and shifted line numbers |
| `traceability.json` | Nine new requirements, new test links and shifted line numbers |

`unassigned` and `unresolved` are empty.

An earlier full run, before any code change, had one failure in `TaskWorkspace_PagesThroughTheCompleteMatchingCollection`. It has passed in every run since. Its cause is unknown.
