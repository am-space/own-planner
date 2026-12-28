# Proposal

## Why

[Issue #125](https://github.com/am-space/own-planner/issues/125): the task card shows UTC clock values as if they were local. A deadline can appear on the wrong day, and “Created” and “Updated” are off by the user's UTC offset. The owner approved two rules on 2026-12-28:

- New deadlines remember whether the user gave only a date. Existing deadlines at exactly midnight UTC count as date-only.
- The card uses the time zone from the weekly review settings, or the browser's if none is selected.

## What Changes

- A deadline with a time is shown with its date and time in the user's time zone. Explicit times without an offset, including midnight, keep their existing UTC meaning.
- Cards honor both IANA and Windows time zone IDs saved in weekly review settings. The settings response gains the read-only field `ianaTimeZoneId`, and the saved preference stays unchanged.
- A deadline given as a date only is shown as that date in every time zone.
- “Created” and “Updated” show their respective local times on task, goal and note cards, which share the same code. After a title edit, “Created” still shows the original time and “Updated” shows the edit time.
- Full task results in MCP and the task detail in the HTTP API gain the field `dueAtIsDateOnly`. `dueAt` keeps its value and format.
- The `taskitem_create` and `taskitem_update` descriptions ask for a plain date when the user gave no time, and `taskitem_get` explains the new field.
- A database migration adds one column and marks existing deadlines at midnight UTC as date-only.

### Outside this change

- **Reports and reviews.** They keep treating every deadline as an exact moment. West of UTC, a date-only deadline can therefore still be reported one day earlier than the card shows it. This needs its own issue.
- When a deadline becomes overdue.
- “Trashed” times in Trash and token times in Settings. By source inspection they have the same UTC problem.
- Focus dates and goal target dates, which stay calendar dates.
- Editing deadlines on the Tasks page.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `task-lifecycle`: adds [TASK-LIFE-12, TASK-LIFE-13 and TASK-LIFE-14](specs/task-lifecycle/spec.md). TASK-LIFE-01 to TASK-LIFE-11 keep their wording.

## Impact

- Domain, Application, Infrastructure (one `AppDbContext` migration), MCP tools, the planner read API and `PlannerPage.tsx`.
- HTTP and MCP changes only add fields: `dueAtIsDateOnly` on tasks and `ianaTimeZoneId` on the weekly review settings. No argument changes.
- Existing deadlines that were set to exactly midnight UTC on purpose lose their time on the card. Their stored value does not change.
