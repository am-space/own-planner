# User calendar and planning periods

General, Week Planning, Day Work and Reflection use the timezone and week-start day explicitly
selected in weekly review settings. Reminders can remain disabled. Calendar reads never enable
reminders, write settings, open a review or consume review guidance.

If no timezone is selected, ordinary reports use UTC and return `fallbackExplanation` asking the
user to select a timezone. The stored week start is retained; unconfigured settings default to
Monday. Chat is instructed to disclose this fallback. No timezone is inferred from the browser,
server or language. [Planner cards](#dates-on-planner-cards) are the only exception. Manual weekly review still requires an explicit timezone.

| `calendarPeriod` | Meaning |
| --- | --- |
| `today` | Current local calendar date |
| `thisWeek` | Complete calendar week containing today, using the configured week start |
| `remainderOfThisWeek` | Today through the last day of the current calendar week, including today |
| `nextWeek` | Complete calendar week immediately after this week |
| `lastWeek` | Complete calendar week immediately before this week |
| `nextSevenDays` | Seven local calendar dates beginning today |
| `lastSevenDays` | Rolling 168 hours ending at the current instant; focus dates cover the local dates touched by that interval |

Ranges include their start and exclude their end. The last day of `thisWeek` stays in the current
week. Weekly review's rule of targeting next week on the final day applies only to that workflow.
An ordinary report does not reuse its target or frozen boundaries. "After today" excludes today;
chat must distinguish this from a remainder including today and clarify ambiguous requested ranges.

The [recurrence engine and shared MCP tools](recurring-tasks.md) reuse these preferences and boundary
helpers for current-plus-next weeks/months and occurrence expiry. They do not add a public
calendar period name. Weekly rule alignment is captured when
configured; current preferences determine reporting periods and expiry of unresolved occurrences.

Focus dates retain their stored calendar-date meaning: a UTC-labelled `FocusAt` of Monday stays
Monday in every timezone. Deadlines, completion times, creation and update times are instants,
compared against the selected local boundaries converted to UTC. For calendar windows, local
midnight gaps advance to the first valid minute; repeated wall times choose the earlier instant.
A DST week can contain 167 or 169 hours. `lastSevenDays` deliberately remains 168 elapsed hours,
so its partial first/last local dates can differ from a seven-date calendar window. An exact midnight
exclusive end excludes the newly starting date from focus membership.

The shared task tools parse `dueAt` values with `Z` or a numeric offset as instants and normalize
them to UTC. Legacy date-only and offset-free deadline inputs retain their clock fields as UTC
(a date-only value means midnight UTC). Focus setters and explicit focus-date queries instead keep
the supplied calendar fields, including any legacy time component, and label them UTC without
applying the supplied offset. For example, `2026-08-19T00:30:00+02:00` is a deadline at
`2026-08-18T22:30:00Z`, but a focus value on August 19 at 00:30. Date-only focus input remains
supported. Existing culture-sensitive date formats remain accepted.

A task also stores whether its deadline was given as a date only (`dueAtIsDateOnly`). A clock time or
an offset makes it a deadline with a time, even at midnight. The stored `dueAt` is midnight UTC in
both cases, and reports and reviews still treat every deadline as an instant.

## Dates on Planner cards

| Value | Display |
| --- | --- |
| Focus date, goal target date, date-only deadline | The calendar date, the same in every timezone |
| Deadline with a time | Date and time in the user's timezone |
| Created and Updated on task, goal and note cards | Date and time in the user's timezone |

The user's timezone is the one selected in weekly review settings. Unlike reports, cards fall back to
the browser's timezone when none is selected, the settings cannot be loaded or the browser does not
support it. If the settings take longer than three seconds, cards open with the browser's timezone and
switch once the settings arrive. Cards read `ianaTimeZoneId` from the settings, because browsers reject Windows names such
as `Central European Standard Time`. The saved `timeZoneId` does not change.

West of UTC, a report can therefore place a date-only deadline one day earlier than its card does.
See [ADR-0045](adr/0045-date-only-deadlines-and-card-time-zone.md) and `TASK-LIFE-12` to
`TASK-LIFE-14` in the [task lifecycle specification](../openspec/specs/task-lifecycle/spec.md).

Previously, task tools used default `DateTime.TryParse`, which converted offset-bearing inputs to
server-local time before domain setters labelled those fields UTC. This could shift persisted
deadlines and focus dates on non-UTC servers. The parsing fix prevents new shifts; existing stored
values are unchanged because the original input and server timezone cannot be recovered reliably.

## Mode behavior and freshness

| Mode | Explicit preload |
| --- | --- |
| General | `general_report_get calendarPeriod=thisWeek` |
| Week Planning | `weekly_report_get calendarPeriod=thisWeek` |
| Day Work | `day_report_get` (resolves local today internally) |
| Reflection | `reflection_report_get calendarPeriod=lastWeek` |

Each turn obtains lightweight `calendar_period_get period=today` metadata from the current clock
and current preferences. Application passes it to the model as request context rather than replayed
history; it refreshes after compaction and does not fetch planner entities. Report/focus calls also
resolve the current clock and read current planning data every time. Chat instructions require a
fresh report for a new date-scoped request, with the requested named period, and actual dates/timezone
in its answer. Natural-language interpretation and tool selection remain model behavior, verified
with scripted orchestration tests rather than claimed as live-model evaluation.

Day Work includes today's focus plans and deadlines with compact overdue warnings through its
[daily execution report](day-work.md). Focus-only requests retain the existing focus query. Reflection still
classifies currently incomplete tasks by current focus membership and preserves its historical
limitations; it cannot reconstruct reopened completions or prior assignments.

## Compatible MCP contracts

All hosts use shared handlers against the host-bound user database. No argument selects a user,
database path or timezone belonging to another account. No route or database migration is added.

- `calendar_period_get` is a new read-only/idempotent lookup accepting optional `period` (default
  `today`). It returns the period name, clock, timezone, week start, local today/start/end dates,
  UTC instant boundaries, rolling marker and nullable fallback explanation.
- `weekly_report_get` and `reflection_report_get` add optional `calendarPeriod`. Omission preserves
  their existing UTC defaults and fields. Named-period results add `calendar` metadata and report
  the selected timezone/semantics. Do not combine a named period with `startDate`, `endAtUtc` or a
  non-default `periodDays`; conflicting inputs return an error. Sample limits remain unchanged.
- `taskitem_list_by_focus_date` accepts only `calendarPeriod=today`, without `focusDate`. The local
  response retains `items`, `totalCount`, `offset`, `limit`, `hasMore` and adds `calendar`. Omission
  retains the old UTC-today/explicit-focusDate path and result shape.
- `general_report_get` adds optional `calendarPeriod`. It preserves every legacy UTC field,
  including rolling upcoming commitments. Its separate `calendar` summary contains local today
  focus/completed counts, today's deadlines, current overdue deadlines, requested-period focus/due
  counts, exact distinct incomplete task count and bounded samples. Today retains at most five
  remaining IDs; the period retains at most five IDs; their shared calendar sample table deduplicates
  IDs and clips titles to 80 UTF-16 units. Do not relabel legacy fields as local calendar values.

General's `thisWeek` calendar summary also includes a deduplicated `attention` overview. Fresh
`general_attention_get` reads provide today-first sections, reason annotations and bounded section
pages. See [General attention](general-attention.md) for exact counts, overlap and drill-down rules.
See [ADR-0029](adr/0029-shared-user-calendar.md) and [weekly review](weekly-review.md).


Planner series start/end and occurrence dates display as returned calendar strings, without
browser timezone conversion. Outstanding predecessor-work indicators use the shared current local
period, not the browser/server date. Weekly Review source pages remain one row per series and
label their independent occurrence totals explicitly. The completed implementation's
[acceptance evidence](recurring-tasks-verification.md) includes date, DST and recovery regressions.
