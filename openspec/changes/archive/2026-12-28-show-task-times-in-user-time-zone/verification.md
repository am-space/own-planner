# Verification evidence

The owner approved the scenarios on 2026-12-28, with Windows time zone names converted on the server. The baseline is `master` at [`34a9a8e`](https://github.com/am-space/own-planner/commit/34a9a8eacd350361312445bd48eaba7e35fe154f). `master` at `bd6ed41`, which changes only process documents, was merged after the checks.

“Channel tests” are `Http_`, `Stdio_` and `InProcess_RejectsInvalidCreation_AndKeepsTasksPrivate`. “Card test” is `Cards_ShowDatesAndTimes_InTheUsersTimeZone`.

| ID | Scenario | Tests |
|---|---|---|
| TASK-LIFE-12 | Reading a deadline through MCP | Channel tests |
| TASK-LIFE-12 | Explicit times without an offset | `Deadlines_AreDateOnly_OnlyWithoutAClockTimeOrOffset` (en-US and pl-PL), channel tests |
| TASK-LIFE-12 | Changing the kind of deadline | `SetDueAt_KeepsTheKindTogetherWithTheValue`, `DeadlineKind_ChangesOnlyWithTheDeadline`, channel tests |
| TASK-LIFE-12 | Deadlines saved before this rule | `Upgrade_MarksOnlyMidnightDeadlinesAsDateOnly_AndKeepsEverythingElse` |
| TASK-LIFE-13 | Deadline with a time, date-only deadline, explicit midnight UTC | Card test in UTC, Warsaw and Los Angeles |
| TASK-LIFE-13 | Selected time zone, selected Windows time zone | `SavedTimeZone_HasAnIanaNameForBrowsers_AndStaysAsSaved`, card test |
| TASK-LIFE-13 | Settings cannot be read | Card test with a failed request and with an unknown zone |
| TASK-LIFE-13 | Settings load slowly | `Cards_Open_WhileTheTimeZoneSettingsAreStillLoading` |
| TASK-LIFE-14 | Browser time zone, a later edit crosses midnight | Card test with separate creation and edit times |

- The card test also checks the focus date, the goal's target date, and “Created” and “Updated” on a goal card and a note card.
- It edits the task and then replaces the two saved times with those from the scenario, so that it does not depend on the clock.
- The card test failed on the old frontend. It also failed for each of four deliberate mistakes: reading “Created” as local time, showing the creation time as “Updated”, ignoring the date-only flag, and using the saved Windows name directly.
- The upgrade test failed before the statement that marks existing deadlines was added to the migration.
- `./scripts/setup.sh` and `./scripts/verify.sh --all` passed: 1,464 backend tests and 53 browser and transport tests.
- In the exported contracts, `openapi.json` gains only `dueAtIsDateOnly`. `mcp-tools.json` changes only the descriptions of `taskitem_create`, `taskitem_update` and `taskitem_get`. The plan named only the first two; `taskitem_get` now explains the new field.
- `ianaTimeZoneId` is not visible in the exports, because the settings endpoints have no typed response there.
- All three IDs have test links. TASK-LIFE-12 is linked to its MCP tools, and the other two to the Tasks page. `unresolved` is empty.
- No language model took part in the tests, so whether the assistant sends a plain date was not measured.

## Review of the implementation

The review of `507d223` found two problems. Both were reproduced by tests before they were fixed, and the full verification above was repeated afterwards.

- `2026-10-05T 00:00` and `2026/10/05T00:00` counted as date-only. The check now finds a clock time after any date format. A temporary comparison of about 1.1 million accepted inputs with a clock time, built from the formats of all .NET cultures, found none that is still taken for a date. It also found no plain date that is taken for a time.
- Cards stayed closed while the settings request did not finish. They now wait at most three seconds. The scenario “Settings load slowly” and the two formats were added to the specification because of this review.
