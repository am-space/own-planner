# Design

## Context

`TaskItem.DueAt` holds a UTC value. The tool handler turns both `2026-10-05` and `2026-10-05T00:00:00Z` into the same value, so the difference is lost there. SQLite does not keep the UTC marker, so the planner API returns times such as `2026-09-30T22:30:00`, which the browser reads as local. `formatDate` in `PlannerPage.tsx` formats deadlines, focus dates, goal target dates and audit times in the same way.

## Goals / Non-Goals

**Goals:**

- One place decides whether a deadline is date-only, and one place in the frontend formats each kind of value.

**Non-Goals:**

- Changing stored deadline values, report boundaries or overdue rules.

## Decisions

### 1. Store a flag next to the deadline

`TaskItem` gains `DueAtIsDateOnly`, a required boolean that is false by default. Only `SetDueAt` changes it, together with the value, so clearing the deadline also clears the flag. Showing every midnight UTC as date-only without a flag would need no migration, but new deadlines at midnight UTC would always be wrong.

### 2. Detect a date-only deadline in the tool handler

Keep the existing `DateTime.TryParse` call in the shared create and update path for validation and UTC conversion. Preserve its culture, styles and handling of omitted, empty and cleared deadlines. Determine the flag separately in `TryReadDeadline` while the original text is available.

On .NET 10, `DateOnly.TryParse` accepts both `2026-10-05T00:00` and `2026-10-05T08:30:00`. First look for a clock time after any date format: digits around a colon, or a `T` between the date and the time, with optional spaces. This also covers `2026-10-05T 00:00` and `2026/10/05T00:00`. Treat these forms as timed even at midnight. For other accepted inputs, set the flag only if the entire text parses as a date with `DateOnly.TryParse` in the same culture and the parsed UTC value is midnight. This preserves culture-specific dates and keeps space-separated times, offsets and `Z` timed. Only the migration infers date-only status from midnight alone.

The application service receives the flag as an optional argument that defaults to “with a time”. The weekly review's deadline action requires an offset, so it always sets a time and needs no change.

### 3. Mark existing deadlines in the migration

The migration is generated with the EF Core command. One SQL statement is added to it, as in `AddTaskTrash`, to mark deadlines whose stored time is exactly midnight, including tasks in Trash and completed tasks. `UpdatedAt` is not touched. The migration test runs against a file database at the previous version.

### 4. Add `dueAtIsDateOnly` to results

`TaskItemDto` and `PlannerTaskDetailDto` gain the field, so MCP clients and the assistant can also tell the two kinds apart. Compact lists, reports and Trash stay as they are. The planner API keeps returning times without a UTC marker: adding one would change existing values for other clients.

### 5. Format three kinds of values separately

| Value | Display |
|---|---|
| Focus date, goal target date, date-only deadline | Calendar date, no conversion |
| Deadline with a time | Date and time in the user's time zone |
| Created, Updated | Format `createdAt` and `updatedAt` independently in the user's time zone |

The frontend treats a time without a marker as UTC. `PlannerPage` reads the zone once through the existing weekly review settings request. The card waits up to three seconds for it, so that the times do not normally change after the card opens. After that it uses the browser's zone, and switches if the settings arrive later. Errors of the card itself are shown at once.

Browsers accept only IANA names, while the settings also accept Windows names such as `Central European Standard Time`. The settings response gains the read-only field `ianaTimeZoneId`, which .NET converts from the saved ID with its built-in mapping: `Central European Standard Time` becomes `Europe/Warsaw`. It is computed when read and never stored, and `timeZoneId` stays as saved. It is null when no zone is selected or no IANA name is known. The owner chose this over a copy of the Unicode mapping table in the frontend, which would need its own updates.

Use the browser's zone only when the request fails, no zone is selected, or the browser rejects the converted name. Share this resolution across task, goal and note cards.

`docs/user-calendar.md` says that no zone is taken from the browser. That stays true for reports and gets an exception for the cards.

### 6. Record the decision

A new ADR records the flag, the rule for existing data and the choice of time zone.

## Risks / Trade-offs

- [An old deadline was set to midnight UTC on purpose] → The card shows it as a date. The value is unchanged, and setting the deadline again corrects it. The owner accepted this.
- [The assistant sends midnight when the user named only a day] → The tool descriptions ask for a plain date. No live model is tested here.
- [The card and the assistant's reports disagree west of UTC on a date-only deadline] → Reports already had this problem. The PR names it, and it needs its own issue.
- [An older server writes to an upgraded database] → A new deadline would keep the old flag. As for earlier migrations, do not run two versions against the same data.

## Migration Plan

Normal startup applies the migration to each user's database. To roll back, stop writes and restore the backups with the previous version. Reverting the schema drops only the flag.
