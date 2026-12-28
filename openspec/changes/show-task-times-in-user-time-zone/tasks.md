# Tasks

Start section 2 only after the owner approves the scenarios and asks to apply the change.

## 1. Review

- [ ] 1.1 The owner approves the [scenarios](specs/task-lifecycle/spec.md).

## 2. Remember date-only deadlines

- [ ] 2.1 TASK-LIFE-12 (domain, service, saved data). Add `DueAtIsDateOnly` and pass it through `TaskItemService`. Test setting, replacing with the other kind, unrelated updates and clearing, with fresh reads from a file database.
- [ ] 2.2 TASK-LIFE-12 (migration). Generate the `AppDbContext` migration and mark existing midnight deadlines. Test the upgrade from the previous version with midnight, timed, missing, completed and trashed cases. Expect every other value to be unchanged.
- [ ] 2.3 TASK-LIFE-12 (tool tests). Detect date-only text in the shared deadline helper. Test a plain date, a culture-specific date, midnight with `Z`, with an offset and without one, and other times. Verify that the existing format, offset and culture tests pass.
- [ ] 2.4 TASK-LIFE-12 (HTTP MCP, stdio, in-process). Return `dueAtIsDateOnly` in full task results. On each channel, check both kinds, a title-only update, replacing and clearing. Update the tool descriptions with the plain-date guidance and `[TASK-LIFE-12]`.

## 3. Show times correctly

- [ ] 3.1 TASK-LIFE-13 (API). Return `dueAtIsDateOnly` in the planner task detail and add it to the frontend types. Verify with a planner read test.
- [ ] 3.2 TASK-LIFE-13, TASK-LIFE-14 (frontend). Split `formatDate` as in the design, read the selected time zone and use the browser's when there is none. Cite both IDs in JSDoc. Verify with lint, build and 3.3.
- [ ] 3.3 TASK-LIFE-07, TASK-LIFE-13, TASK-LIFE-14 (browser tests). In UTC, Warsaw and Los Angeles, check both kinds of deadline, explicit midnight UTC, the focus date, “Created” and “Updated”. Repeat with Warsaw selected in the settings, and with a failing settings request. Check “Created” on a goal card and a note card, and that a goal's target date does not move. Confirm that the deadline and “Created” checks fail before the fix.
- [ ] 3.4 Update `docs/user-calendar.md`, `docs/database-schema.md` and `docs/ai-integration.md`, and add an ADR. Verify the links.

## 4. Verification

- [ ] 4.1 Run `./scripts/setup.sh`, `./scripts/verify.sh --all`, `openspec validate --all --strict` and the `openspec-verify-change` check. Record evidence for each scenario in `verification.md`.
- [ ] 4.2 Compare the exported contracts with `master`. Expect only the new field, the two tool descriptions and the new requirement links.

## Workflow follow-up

- Sync `task-lifecycle`, archive the change and repeat strict validation in the same PR.
- Check that TASK-LIFE-12 has MCP and test links, and TASK-LIFE-13 and TASK-LIFE-14 have frontend and test links, in the traceability map, and that none is in `unresolved`.
- In the PR, describe the migration, the new field and the known gap in reports.
