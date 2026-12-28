# Spec Delta

## ADDED Requirements

### Requirement: TASK-LIFE-12 Remember whether a deadline has a time

The system SHALL remember whether a deadline was given as a date only or with a time, and SHALL include this in full task results through MCP. An explicit time without an offset SHALL count as a time in UTC, including midnight. Only setting, replacing or clearing the deadline changes it. Deadlines saved before this rule at exactly midnight UTC SHALL count as date-only, and all others as having a time.

#### Scenario: Reading a deadline through MCP
- **WHEN** the user creates one task with the deadline `2026-10-05` and one with `2026-10-05T00:00:00Z`
- **THEN** reading them through MCP returns `2026-10-05T00:00:00` for both, and marks only the first as date-only

#### Scenario: Explicit times without an offset
- **WHEN** the user creates a task with the deadline `2026-10-05T00:00`
- **THEN** a fresh MCP read returns `dueAt` of `2026-10-05T00:00:00` and `dueAtIsDateOnly: false`
- **WHEN** the user replaces the deadline with `2026-10-05T08:30:00`
- **THEN** a fresh MCP read returns `dueAt` of `2026-10-05T08:30:00` and `dueAtIsDateOnly: false`
- **WHEN** the user creates tasks with the deadlines `2026-10-05T 00:00` and `2026/10/05T00:00`
- **THEN** fresh MCP reads return `dueAt` of `2026-10-05T00:00:00` and `dueAtIsDateOnly: false` for both

#### Scenario: Changing the kind of deadline
- **GIVEN** a task has the deadline `2026-10-05`
- **WHEN** the user changes only the title
- **THEN** the deadline is still date-only
- **WHEN** the user replaces the deadline with `2026-10-05T00:00:00Z` and later with `2026-10-06`
- **THEN** it first has a time and then is date-only again
- **WHEN** the user clears the deadline
- **THEN** the task has no deadline and is not marked as date-only

#### Scenario: Deadlines saved before this rule
- **GIVEN** the user's data holds one deadline at midnight UTC on 5 October 2026, one at 22:30 UTC on 30 September 2026 and one task without a deadline
- **WHEN** the system is upgraded
- **THEN** only the first deadline is date-only
- **AND** all deadlines, update times and other details are the same as before

### Requirement: TASK-LIFE-13 Show a deadline on the correct day

The task card SHALL show a date-only deadline as that calendar date in every time zone, and any other deadline as the date and time of that moment in the user's time zone. The card SHALL honor the weekly review time zone whether saved as an IANA ID or a supported Windows ID. It SHALL use the browser's zone only if the preference is absent, cannot be read or remains unusable after mapping.

The examples use the en-US format.

#### Scenario: Deadline with a time
- **GIVEN** the user has not selected a time zone in the weekly review settings
- **WHEN** the user sets a deadline to `2026-10-01T00:30:00+02:00` and opens the card in browsers set to UTC, Warsaw and Los Angeles time
- **THEN** the due date shows 9/30/2026, 10:30:00 PM in UTC, 10/1/2026, 12:30:00 AM in Warsaw and 9/30/2026, 3:30:00 PM in Los Angeles

#### Scenario: Date-only deadline
- **WHEN** the user sets a deadline to `2026-10-05` and opens the card in browsers set to UTC, Warsaw and Los Angeles time
- **THEN** the due date shows 10/5/2026 without a time in all three

#### Scenario: Explicit midnight UTC
- **GIVEN** the user has not selected a time zone in the weekly review settings
- **WHEN** the user sets a deadline to `2026-10-05T00:00:00Z` and opens the card in a browser set to Los Angeles time
- **THEN** the due date shows 10/4/2026, 5:00:00 PM
- **AND** setting the deadline to `2026-10-05T00:00` shows the same date and time

#### Scenario: Selected time zone
- **GIVEN** the user selected Warsaw in the weekly review settings
- **WHEN** the user opens the card of a task with the deadline `2026-10-01T00:30:00+02:00` in a browser set to Los Angeles time
- **THEN** the due date shows 10/1/2026, 12:30:00 AM

#### Scenario: Selected Windows time zone
- **GIVEN** the user saved `Central European Standard Time` through the weekly review settings API
- **WHEN** the user opens a task with deadline `2026-10-01T00:30:00+02:00` in a browser set to Los Angeles time
- **THEN** the due date shows 10/1/2026, 12:30:00 AM, just as for `Europe/Warsaw`
- **AND** reading the settings again returns `Central European Standard Time`

#### Scenario: Settings cannot be read
- **GIVEN** the weekly review settings cannot be loaded
- **WHEN** the user opens a task card
- **THEN** the card opens and shows its times in the browser's time zone

#### Scenario: Settings load slowly
- **GIVEN** the user selected Warsaw, and the weekly review settings request does not finish
- **WHEN** the user opens a task card in a browser set to Los Angeles time
- **THEN** the card opens within a few seconds and shows its times in Los Angeles time
- **WHEN** the settings arrive later
- **THEN** the card shows its times in Warsaw time

### Requirement: TASK-LIFE-14 Show creation and update times in the user's time zone

The task card SHALL show “Created” and “Updated” as the date and time of those moments in the user's time zone, as defined in TASK-LIFE-13.

#### Scenario: Browser time zone
- **GIVEN** the user has not selected a time zone in the weekly review settings
- **WHEN** the user opens the card of a new task in browsers set to UTC, Warsaw and Los Angeles time
- **THEN** “Created” and “Updated” show the actual creation time on the local clock of each time zone

#### Scenario: A later edit crosses midnight in the selected time zone
- **GIVEN** the user selected `Europe/Warsaw` and created a task at `2026-09-30T21:45:00Z`
- **WHEN** the user changes its title at `2026-09-30T22:30:00Z` and reopens the card in a Los Angeles browser using en-US
- **THEN** “Created” still shows 9/30/2026, 11:45:00 PM
- **AND** “Updated” shows 10/1/2026, 12:30:00 AM
