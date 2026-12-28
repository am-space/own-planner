# Tasks

Start section 2 only after the owner approves the scenarios and asks to apply the change.

## 1. Review

- [x] 1.1 The owner approves the [scenarios](specs/task-lifecycle/spec.md). Approved on 2026-12-28, with Windows names converted on the server.

## 2. Remember date-only deadlines

- [x] 2.1 TASK-LIFE-12 (domain, service, saved data). Add `DueAtIsDateOnly` and pass it through `TaskItemService`. Test setting, replacing with the other kind, unrelated updates and clearing, with fresh reads from a file database.
- [x] 2.2 TASK-LIFE-12 (migration). Generate the `AppDbContext` migration and mark existing midnight deadlines. Test the upgrade from the previous version with midnight, timed, missing, completed and trashed cases. Expect every other value to be unchanged.
- [x] 2.3 TASK-LIFE-12 (tool tests). Detect explicit times in the original text before classifying a date. For both creation and update, test `2026-10-05T00:00` and `2026-10-05T08:30:00` in en-US and pl-PL. Expect both to retain their UTC clock values and have `dueAtIsDateOnly: false`. Also cover plain and culture-specific dates, space-separated times, `Z` and numeric offsets. Keep existing parsing tests passing.
- [x] 2.4 TASK-LIFE-12 (HTTP MCP, stdio, in-process). Return `dueAtIsDateOnly` in full task results. On each channel, check both kinds, a title-only update, replacing and clearing. Verify `dueAt` and the flag on fresh reads after creating and replacing the two offset-free deadlines in 2.3. Update the tool descriptions with the plain-date guidance and `[TASK-LIFE-12]`.

## 3. Show times correctly

- [x] 3.1 TASK-LIFE-13 (API). Return `dueAtIsDateOnly` in the planner task detail and add it to the frontend types. Verify with a planner read test.
- [x] 3.2 TASK-LIFE-13 (settings). Add the computed `ianaTimeZoneId` to the weekly review preferences. Test an IANA name, Windows names, no selection and an unknown name, and that the stored value does not change.
- [x] 3.3 TASK-LIFE-13, TASK-LIFE-14 (frontend). Split `formatDate` as in the design. Read `ianaTimeZoneId` once for all cards, and fall back to the browser's zone. Cite both IDs in JSDoc. Verify with lint, build and the browser tests below.
- [x] 3.4 TASK-LIFE-07, TASK-LIFE-13, TASK-LIFE-14 (browser tests). In UTC, Warsaw and Los Angeles, check both kinds of deadline, explicit midnight with and without `Z`, the focus date, “Created” and “Updated”. Repeat with Warsaw selected, a failed settings request and an unrecognized zone with no mapping. Check “Created” on a goal card and a note card, and that a goal's target date does not move. Confirm that the deadline and “Created” checks fail before the fix.
- [x] 3.5 TASK-LIFE-13 (browser test). Save `Central European Standard Time` through the settings API. In Los Angeles, verify the same next-day deadline as for `Europe/Warsaw` and read back the unchanged Windows ID.
- [x] 3.6 TASK-LIFE-14 (browser test). Use the distinct creation and title edit times in the scenario. Reopen the card and assert each timestamp independently across Warsaw midnight. Use deterministic test data to avoid waiting on the clock.
- [x] 3.7 Update `docs/user-calendar.md`, `docs/database-schema.md` and `docs/ai-integration.md`, and add an ADR. Verify the links.

## 4. Verification

- [x] 4.1 Run `./scripts/setup.sh`, `./scripts/verify.sh --all`, `openspec validate --all --strict` and the `openspec-verify-change` check. Record evidence for each scenario in `verification.md`.
- [x] 4.2 Compare the exported contracts with `master`. Expect only the new fields, the three tool descriptions and the new requirement links.

## Workflow follow-up

- Sync `task-lifecycle`, archive the change and repeat strict validation in the same PR.
- Check that TASK-LIFE-12 has MCP and test links, and TASK-LIFE-13 and TASK-LIFE-14 have frontend and test links, in the traceability map, and that none is in `unresolved`.
- In the PR, describe the migration, the new field and the known gap in reports.
