# Spec Delta

## ADDED Requirements

### Requirement: TASK-LIFE-10 Reject creation with an invalid deadline

If a new task is given a deadline that is not a valid date, the system SHALL reject the whole request, report an invalid deadline and create nothing. A deadline made only of spaces is invalid. Omitting the deadline, or sending null or an empty string, SHALL create the task without a deadline. Valid deadlines follow the same rules as in TASK-LIFE-05.

#### Scenario: Invalid deadline
- **WHEN** the user tries to create a task in one of their active lists with the deadline “invalid”, then `2026-02-30` and then `"   "`
- **THEN** each response reports an invalid deadline, as an update with the same value does
- **AND** the number of tasks stays the same

#### Scenario: No deadline
- **WHEN** the user creates one task without a deadline, one with a null deadline and one with the deadline `""`
- **THEN** all three tasks are created, and a fresh read shows no deadline for any of them

#### Scenario: Valid deadline
- **WHEN** the user creates one task with the deadline `2026-10-01T00:30:00+02:00` and one with `2026-11-02`
- **THEN** reading them through MCP returns `2026-09-30T22:30:00` and `2026-11-02T00:00:00`

#### Scenario: Correcting the deadline
- **GIVEN** creating a task was rejected because of its deadline
- **WHEN** the user repeats the request with a valid deadline
- **THEN** exactly one task with that title exists, and it has the corrected deadline
