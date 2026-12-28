# Spec Delta

## ADDED Requirements

### Requirement: TASK-LIFE-12 Remember whether a deadline has a time

The system SHALL remember whether a deadline was given as a date only or with a time, and SHALL include this when a task is read through MCP. Only setting, replacing or clearing the deadline changes it. Deadlines saved before this rule at exactly midnight UTC SHALL count as date-only, and all others as having a time.

#### Scenario: Reading a deadline through MCP
- **WHEN** the user creates one task with the deadline `2026-10-05` and one with `2026-10-05T00:00:00Z`
- **THEN** reading them through MCP returns `2026-10-05T00:00:00` for both, and marks only the first as date-only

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

The task card SHALL show a date-only deadline as that calendar date in every time zone, and any other deadline as the date and time of that moment in the user's time zone. The user's time zone is the one selected in the weekly review settings. If none is selected or the settings cannot be read, it is the browser's.

The examples use the en-US format.

#### Scenario: Deadline with a time
- **GIVEN** the user has not selected a time zone in the weekly review settings
- **WHEN** the user sets a deadline to `2026-10-01T00:30:00+02:00` and opens the card in browsers set to UTC, Warsaw and Los Angeles time
- **THEN** the due date shows 9/30/2026, 10:30:00 PM in UTC, 10/1/2026, 12:30:00 AM in Warsaw and 9/30/2026, 3:30:00 PM in Los Angeles

#### Scenario: Date-only deadline
- **WHEN** the user sets a deadline to `2026-10-05` and opens the card in browsers set to UTC, Warsaw and Los Angeles time
- **THEN** the due date shows 10/5/2026 without a time in all three

#### Scenario: Explicit midnight UTC
- **WHEN** the user sets a deadline to `2026-10-05T00:00:00Z` and opens the card in a browser set to Los Angeles time
- **THEN** the due date shows 10/4/2026, 5:00:00 PM

#### Scenario: Selected time zone
- **GIVEN** the user selected Warsaw in the weekly review settings
- **WHEN** the user opens the card of a task with the deadline `2026-10-01T00:30:00+02:00` in a browser set to Los Angeles time
- **THEN** the due date shows 10/1/2026, 12:30:00 AM

#### Scenario: Settings cannot be read
- **GIVEN** the weekly review settings cannot be loaded
- **WHEN** the user opens a task card
- **THEN** the card opens and shows its times in the browser's time zone

### Requirement: TASK-LIFE-14 Show creation and update times in the user's time zone

The task card SHALL show “Created” and “Updated” as the date and time of those moments in the user's time zone, as defined in TASK-LIFE-13.

#### Scenario: Browser time zone
- **GIVEN** the user has not selected a time zone in the weekly review settings
- **WHEN** the user opens the card of a new task in browsers set to UTC, Warsaw and Los Angeles time
- **THEN** “Created” and “Updated” show the actual creation time on the local clock of each time zone

#### Scenario: Selected time zone
- **GIVEN** the user selected Warsaw in the weekly review settings
- **WHEN** the user opens the card in a browser set to Los Angeles time
- **THEN** “Created” and “Updated” show Warsaw time
