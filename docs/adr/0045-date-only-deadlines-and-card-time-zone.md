# ADR-0045: Date-only deadlines and the time zone of Planner cards

**Date:** 2026-12-28\
**Status:** Accepted\
**Deciders:** OwnPlanner maintainers

## Context

[#125](https://github.com/am-space/own-planner/issues/125): Planner cards showed UTC clock values as
if they were local, so a deadline could appear on the wrong day. Converting every deadline to local
time would have moved deadlines given as a plain date, because a plain date and an explicit midnight
UTC were stored as the same value.

Required behavior is `TASK-LIFE-12` to `TASK-LIFE-14` in the
[task lifecycle specification](../../openspec/specs/task-lifecycle/spec.md).

## Decision

### 1. Store the kind of deadline

`TaskItem.DueAtIsDateOnly` is set only together with `DueAt`. The MCP tool handler decides the kind,
because only it sees the original text. A clock time or an offset means a deadline with a time, even at
midnight. `DateOnly.TryParse` also accepts some clock times, such as `2026-10-05T08:30:00`, so the
handler looks for a clock time first. `DueAt` keeps its value and format, and the flag is added to full task results.

### 2. Treat earlier midnight deadlines as date-only

The `AddDateOnlyDeadlines` migration marks deadlines at exactly midnight UTC. The original input was
not stored, and a plain date is the likelier source.

### 3. Use the selected time zone, then the browser's

Cards use the zone from weekly review settings. If it is missing or cannot be used, they use the
browser's zone. A card waits up to three seconds for the settings, then opens with the browser's zone
and switches if they arrive later. Reports keep their UTC fallback from [ADR-0029](0029-shared-user-calendar.md).

The settings accept Windows names, which browsers reject. The server adds a computed `ianaTimeZoneId`
and leaves the saved name unchanged.

## Consequences

### Positive

- A deadline appears on the day the user meant, in every time zone.
- MCP clients can tell the two kinds of deadline apart.

### Negative / Trade-offs

- An earlier deadline set to midnight UTC on purpose shows no time until it is set again.
- Reports and reviews still treat a date-only deadline as midnight UTC. West of UTC they can place it
  one day earlier than the card does.
- Times on the Trash and Settings pages are not covered.

## Alternatives Considered

- **Show every midnight UTC as a date** — rejected: a new deadline at midnight UTC would always be wrong.
- **Add a UTC marker to every API value** — rejected: it changes existing values for other clients and
  moves calendar dates west of UTC.
- **Map Windows names in the frontend** — rejected: it needs a copy of the Unicode table, which .NET
  already provides.

## Related Files

| File | Role |
|---|---|
| `OwnPlanner.Domain/Tasks/TaskItem.cs` | Deadline value and kind |
| `OwnPlanner.Mcp.Tools/TaskItemTools.cs` | Detection of a date without a time |
| `OwnPlanner.Infrastructure/Migrations/20261228160439_AddDateOnlyDeadlines.cs` | Column and existing data |
| `OwnPlanner.Application/WeeklyReviews/WeeklyReviewCalendar.cs` | IANA name of the selected zone |
| `OwnPlanner.Web/ownplanner.web.client/src/utils/dateFormat.ts` | Card formatting and fallback |
