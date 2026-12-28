# Verification evidence

## Baseline

| Item | Value |
|---|---|
| Revision | [`64ac679`](https://github.com/am-space/own-planner/commit/64ac67973630839019aac38c6fc224c887d1b3b6), `origin/master` on 2026-12-27 |
| CI | [Run 52180863557](https://github.com/am-space/own-planner/actions/runs/52180863557), passed |
| Exports | [`api-contracts`](https://github.com/am-space/own-planner/actions/runs/52180863557/artifacts/18005791011): 75 MCP tools, 44 HTTP operations |
| Since the issue was written | #120 and #121 were merged after `29d22cc`. They added the baseline skill and translated documents. |

## How it was checked

A temporary test ran the original 28 scenarios against this revision on 2026-12-27, using a real server, new users and temporary databases. It called the tools through HTTP MCP, stdio and the in-process adapter used by chat, and opened Tasks in Chromium. All 127 checks passed (HTTP 44, in-process 44, stdio 39; the browser checks do not apply to stdio). The test is not in the repository. Section 2 of the [tasks](tasks.md) turns the uncovered cases into permanent tests.

The scenario “Empty deadline and a deadline made of spaces” was added after review. On 2026-12-28 it was run through the stdio server with a new database, and it passed. All three channels call the same `UpdateTask` code, but the scenario has not been run through HTTP MCP or the in-process adapter.

No language model took part. These results show what the tools do, not when a model chooses to call them.

## Scenario evidence

Every scenario passed on all three tool channels, except the one added after review, which was run on stdio only. “Card” means it was also checked in Tasks. “Partial” names what the existing tests leave out.

| ID | Scenario | Existing tests | Gap |
|---|---|---|---|
| TASK-LIFE-01 | Completing a task (card) | `CompleteAsync_Gets_Updates`, `ExerciseTaskContractAsync` | Partial: other details (task 2.1), status Completed on the card (task 2.7) |
| TASK-LIFE-01 | Repeating the completion | `Complete_Then_Reopen_Idempotent`, `CompletionSnapshotSurvivesLaterEditsAndReopeningClearsIt` | Partial: update time. Task 2.1 |
| TASK-LIFE-02 | Title and list only | `ExerciseTaskContractAsync` | Partial: details that were not given. Task 2.7 |
| TASK-LIFE-02 | Optional details | `Ctor_Valid_SetsProperties` (trimming), `CreateAsync_SetsGoalId_InDto`, `TaskDeadlines_CreateAndUpdate_PreserveUtcInstant` | Partial: all details together in a fresh read. Task 2.7 |
| TASK-LIFE-02 | Finding the new task in Tasks (card) | `TaskWorkspace_PreservesChatAndUrlState_WhileInspectingReadOnlyDetails` | Partial: status and list on the card. Task 2.7 |
| TASK-LIFE-03 | Blank title | `Ctor_EmptyTitle_Throws` | Partial: spaces, channels, task count. Task 2.2 |
| TASK-LIFE-03 | Missing list | `CreateAsync_ThrowsKeyNotFoundException_WhenTaskListNotFound` | Partial: channels, task count. Task 2.2 |
| TASK-LIFE-03 | Another user's list | None | Task 2.2 |
| TASK-LIFE-04 | Changing only the title | `UpdateAsync_OnlyUpdatesProvidedFields` | Partial: checks only the description. Task 2.3 |
| TASK-LIFE-04 | A request without changes | None | Task 2.3 |
| TASK-LIFE-04 | Changing importance | `UpdateAsync_UpdatesIsImportant` | Partial: other details. Task 2.3 |
| TASK-LIFE-04 | Clearing the description | `SetDescription_EmptyString_SetsToNull` | Partial: saved result. Task 2.3 |
| TASK-LIFE-04 | Editing a completed task | `UpdateAsync_ClearDueAt_PreservesUnrelatedFields` | Partial: covers the deadline, not the title. Task 2.3 |
| TASK-LIFE-05 | Omitted, null and empty values | `UpdateAsync_NullOrOmittedDatePreservesDeadline_AndPositionalCallerCanReplaceIt`, `UpdateTask_WithoutClearing_PreservesOrdinaryDateParsing` | None |
| TASK-LIFE-05 | Explicit clearing | `UpdateAsync_ClearDueAt_PreservesUnrelatedFields`, `ClearDeadline_PersistsAndRefreshesCommitmentsWithoutChangingFocus` | None |
| TASK-LIFE-05 | Clearing with another date in the same request | `UpdateTask_ClearDueAt_SkipsParsingAndReturnsNullDeadline` | None |
| TASK-LIFE-05 | Time zone offset and date only | `TaskDeadlines_CreateAndUpdate_PreserveUtcInstant`, `ExerciseTaskContractAsync` | None |
| TASK-LIFE-06 | Invalid deadline with a valid title | `UpdateTask_InvalidDate_ReturnsErrorBeforeAnyMutation` | Partial: saved result, `2026-02-30`. Task 2.4 |
| TASK-LIFE-06 | Empty deadline and a deadline made of spaces | `UpdateTask_WithoutClearing_PreservesOrdinaryDateParsing` | Partial: title change, spaces, saved result. Task 2.4 |
| TASK-LIFE-06 | Blank title with other changes | `SetTitle_EmptyTitle_Throws` | Partial: other changes, saved result. Task 2.4 |
| TASK-LIFE-07 | Planning a day (card) | `SetFocusDateAsync_SetsFocusAtAndUpdates` | Partial: deadline, card in three time zones. Task 2.5 |
| TASK-LIFE-07 | Focus date with an offset | `FocusDates_SetAndList_PreserveSelectedCalendarFields`, `ExerciseTaskContractAsync` | None |
| TASK-LIFE-07 | Clearing the focus date | `FocusDates_EmptyInput_ClearsFocus`, `ClearFocusDateAsync_ClearsFocusAtAndUpdates` | Partial: deadline. Task 2.5 |
| TASK-LIFE-07 | Invalid focus date | `FocusDates_InvalidInput_ReturnsErrorsWithoutServiceCalls` | None |
| TASK-LIFE-08 | Reopening | `Complete_Then_Reopen_Idempotent`, `CompletionSnapshotSurvivesLaterEditsAndReopeningClearsIt` | Partial: other details. Task 2.1 |
| TASK-LIFE-08 | Repeating the reopening | `Complete_Then_Reopen_Idempotent` | Partial: update time. Task 2.1 |
| TASK-LIFE-08 | Completing after reopening | `CompletionSnapshotSurvivesLaterEditsAndReopeningClearsIt` | Partial: new time. Task 2.1 |
| TASK-LIFE-09 | Reading another user's task | `Http_DiscoveryAndCalls_PreserveContractsAndBearerTenantIsolation`, `Stdio_DiscoveryAndCalls_PersistAcrossProcessRestartAndIsolateUserFiles`, `PlannerApi_IsolatesEveryReadSurface_AndRejectsUnauthenticatedRequests` | None |
| TASK-LIFE-09 | Changing another user's task | `Http_DiscoveryAndCalls_PreserveContractsAndBearerTenantIsolation`, `ClearDeadline_RespectsTenantAndDelegationScopeAndProposalRestrictions` | Partial: focus date, importance, completion and reopening, stdio. Task 2.6 |

### Differences between channels

- For a blank title, the in-process adapter reports “Title is required”. HTTP MCP and stdio report only “An error occurred invoking 'taskitem_create'” or `'taskitem_update'` (D4).
- The in-process adapter leaves out creation and update times. For that channel, update times were compared through HTTP MCP for the same user.
- The Tasks page and its HTTP API cannot create, edit, complete or reopen a task. Those scenarios do not apply there.

## Discrepancies for the owner

None of these is part of the requirements. D1–D3 need a decision before the change is applied. D4 and D5 can wait.

### D1. An invalid deadline is silently dropped on creation

**NEEDS CLARIFICATION:** should creation reject an invalid deadline, as an update does?

- **Steps:** call `taskitem_create` with a title, a list and `dueAt: "2026-02-30"`, `"invalid"` or `"   "`.
- **Observed:** the task is created with no deadline and no warning. The same value in `taskitem_update` returns “Invalid date format for dueAt” and saves nothing.
- **Sources:** `CreateTask` and `UpdateTask` in `OwnPlanner.Mcp.Tools/TaskItemTools.cs`. The test `CreateTask_InvalidDeadline_PreservesLegacyCreationWithoutDeadline` keeps this on purpose as legacy behavior.
- **Recommendation:** reject invalid, nonempty deadlines in a separate change. A user can believe that a deadline was saved when it was not. An empty string should still create a task without a deadline. The review recommends the same.

### D2. A task can be created in an archived list

**NEEDS CLARIFICATION:** should an archived list accept new ordinary tasks?

- **Steps:** archive a list with `tasklist_archive`, then call `taskitem_create` with its ID.
- **Observed:** the task is created and `taskitem_list_items` returns it. By source inspection, creating a recurring series in an archived list is rejected (`RecurringTaskManagement.cs`), and reports leave out tasks in archived lists.
- **Recommendation:** reject it, in a separate change, to match recurring tasks. Otherwise the new task is missing from planning reports. The review recommends the same. Until this is decided, TASK-LIFE-02 covers active lists only.

### D3. The card shows times in UTC as if they were local

**NEEDS CLARIFICATION:** is this a bug to fix separately, and which day should a date-only deadline show?

- **Steps:** set a deadline of `2026-10-01T00:30:00+02:00` and open the card in a browser set to Warsaw time.
- **Observed:** the card shows 9/30/2026, although the deadline is 1 October in Warsaw. “Created” and “Updated” show the UTC clock in every time zone, one hour behind Warsaw in December.
- **Sources:** times read from the database reach the browser without a UTC marker, so `formatDate` in `PlannerPage.tsx` treats them as local. [The calendar guide](../../../docs/user-calendar.md) defines deadlines and these times as exact moments.
- **Recommendation:** fix it in a separate issue. Adding the marker alone would show a deadline entered as `2026-10-05` as 4 October in Los Angeles, so the fix needs a rule for date-only deadlines. The review recommends keeping them on the selected calendar day. The stored value cannot show whether the user gave only a date or an explicit midnight UTC, so the fix also needs a design decision about that difference.

### D4. The reason for a rejected title is hidden from external clients

- **Observed:** see [differences between channels](#differences-between-channels).
- **Recommendation:** treat it as a later improvement. TASK-LIFE-03 and TASK-LIFE-06 stay correct either way.

### D5. Any goal ID is accepted

- **Steps:** create or update a task with a random `goalId`, or with the ID of another user's goal.
- **Observed:** the ID is saved. For a random ID, the card shows no goal. No goal data of the other user is returned.
- **Sources:** `TaskItem.GoalId` is documented in code as a reference that may be stale.
- **Recommendation:** decide it in the `goal-links` slice.
