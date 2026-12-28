# task-lifecycle Specification

## Purpose

Users can record a one-time task, change its details, complete it and reopen it. Each action changes only what the user asked for, and the task stays private to its owner.

## Requirements

### Requirement: TASK-LIFE-01 Completion time of an ordinary task

Completing an open ordinary task SHALL mark it completed and record the time. Completing it again SHALL succeed without changing the task. The color and goal recorded at completion follow `TASK-COLOR-09`.

#### Scenario: Completing a task
- **GIVEN** an open task has a description, a deadline, a focus date and a goal
- **WHEN** the user completes it through MCP
- **THEN** a fresh read shows it completed with a completion time and its other details unchanged
- **AND** its card in Tasks shows the status Completed

#### Scenario: Repeating the completion
- **GIVEN** the user completed a task at T1
- **WHEN** the user completes the same task again at T2
- **THEN** the request succeeds
- **AND** a fresh read still shows T1 as the completion time and the same update time as before the repeat

### Requirement: TASK-LIFE-02 Create a task in an active list

Users SHALL be able to create a task through MCP by giving a title and one of their active lists. Details that were not given SHALL stay empty. Spaces around the title and description are removed.

#### Scenario: Title and list only
- **WHEN** the user creates “Renew the domain” in one of their active lists without other details
- **THEN** the task is open and not important, and has no description, deadline, focus date, goal or completion time

#### Scenario: Optional details
- **WHEN** the user creates “  Renew the domain  ” in one of their active lists with the description “  Ask for an invoice  ”, a deadline and an existing goal
- **THEN** a fresh read shows “Renew the domain”, “Ask for an invoice”, that deadline and that goal

#### Scenario: Finding the new task in Tasks
- **GIVEN** the user created “Renew the domain” with a description in an active list through MCP
- **WHEN** the user finds it in Tasks and opens its card
- **THEN** the row shows the title and the list name
- **AND** the card shows the title, the full description, the status Open and the list name

### Requirement: TASK-LIFE-03 Reject a task without a title or an accessible list

The system SHALL reject creation when the title is missing or blank, or when the list does not exist among the user's lists. A rejected request SHALL NOT create a task.

#### Scenario: Blank title
- **WHEN** the user tries to create a task with an empty title and then with a title made of spaces
- **THEN** both requests fail and the number of tasks stays the same

#### Scenario: Missing list
- **WHEN** the user tries to create a task with a list ID that does not exist
- **THEN** the response says that the list was not found and the number of tasks stays the same

#### Scenario: Another user's list
- **GIVEN** a list exists only in user A's data
- **WHEN** user B tries to create a task with that list ID
- **THEN** the response matches the response for a missing list, apart from the list ID repeated from the request
- **AND** neither user has a new task

### Requirement: TASK-LIFE-04 Change only the requested details

An update SHALL change only the details included in the request. Omitted details SHALL keep their values, whether the task is open or completed. Preservation of color follows `TASK-COLOR-03`.

#### Scenario: Changing only the title
- **GIVEN** an important green task has a description, a deadline, a focus date and a goal
- **WHEN** the user changes only the title
- **THEN** a fresh read shows the new title
- **AND** the description, list, importance, deadline, focus date, goal, color and status are unchanged

#### Scenario: A request without changes
- **WHEN** the user sends an update that contains only the task ID
- **THEN** the request succeeds and the task, including its update time, is unchanged

#### Scenario: Changing importance
- **WHEN** the user marks a task as important and later removes the mark
- **THEN** a fresh read shows the latest choice each time and all other details are unchanged

#### Scenario: Clearing the description
- **GIVEN** a task has a description
- **WHEN** the user sends a blank description
- **THEN** the task has no description and all other details are unchanged

#### Scenario: Editing a completed task
- **GIVEN** the user completed a task at T1
- **WHEN** the user changes its title
- **THEN** the task has the new title and is still completed at T1

### Requirement: TASK-LIFE-05 Set, keep and clear a deadline

Users SHALL be able to set, replace and explicitly clear a deadline. Omitting the deadline, or sending null or an empty string, SHALL keep it. A time with an offset SHALL keep the same moment. A date without a time means midnight UTC. Clearing SHALL take precedence over a deadline in the same request.

#### Scenario: Omitted, null and empty values
- **GIVEN** a task has a deadline
- **WHEN** the user updates the task without a deadline, then with a null deadline and then with an empty string
- **THEN** the deadline is unchanged after each request

#### Scenario: Explicit clearing
- **GIVEN** an important task has a deadline, a focus date and a goal
- **WHEN** the user explicitly clears the deadline
- **THEN** the response and a fresh read confirm that there is no deadline
- **AND** the importance, focus date, goal, color and status are unchanged

#### Scenario: Clearing with another date in the same request
- **WHEN** the user clears the deadline and also sends a valid or invalid date in the same request
- **THEN** the request succeeds and the task has no deadline

#### Scenario: Time zone offset and date only
- **WHEN** the user sets the deadline to `2026-10-01T00:30:00+02:00`
- **THEN** reading the task through MCP returns `2026-09-30T22:30:00`, which is the same moment in UTC
- **WHEN** the user replaces it with `2026-11-02`
- **THEN** reading the task through MCP returns `2026-11-02T00:00:00`

### Requirement: TASK-LIFE-06 Reject an invalid update as a whole

If an update contains a blank title or an invalid deadline that is not being cleared, the system SHALL reject the whole request and keep every stored value. A deadline made only of spaces is invalid. An empty string is not: it counts as omitted, as in TASK-LIFE-05.

#### Scenario: Invalid deadline with a valid title
- **GIVEN** a task has a deadline
- **WHEN** the user sends a new title together with the deadline “invalid” or `2026-02-30`
- **THEN** the response reports an invalid deadline and the title and deadline are unchanged

#### Scenario: Empty deadline and a deadline made of spaces
- **GIVEN** a task has a deadline
- **WHEN** the user sends a new title together with the deadline `""`
- **THEN** the request succeeds, the title is changed and the deadline is unchanged
- **WHEN** the user sends another title together with the deadline `"   "`
- **THEN** the response reports an invalid deadline and the title and deadline are unchanged

#### Scenario: Blank title with other changes
- **GIVEN** a task has a description and a deadline
- **WHEN** the user sends a blank title, a new description and a request to clear the deadline
- **THEN** the request fails and the title, description and deadline are unchanged

### Requirement: TASK-LIFE-07 Focus date is separate from the deadline

Users SHALL be able to set, replace and clear the date on which they plan to work on a task. The date SHALL stay the calendar date the user chose, whatever the offset or viewing time zone. Changing it SHALL NOT change the deadline.

#### Scenario: Planning a day
- **GIVEN** a task has a deadline of 30 September
- **WHEN** the user sets the focus date to 5 October
- **THEN** a fresh read shows 5 October as the focus date and the same deadline
- **AND** the card shows 5 October in browsers set to UTC, Warsaw and Los Angeles time

#### Scenario: Focus date with an offset
- **WHEN** the user sets the focus date to `2026-10-05T23:30:00-07:00`
- **THEN** the focus date is still 5 October

#### Scenario: Clearing the focus date
- **WHEN** the user clears the focus date of a task that has a deadline
- **THEN** the task has no focus date and the deadline is unchanged

#### Scenario: Invalid focus date
- **WHEN** the user sets the focus date to “invalid”
- **THEN** the response reports an invalid focus date and the task is unchanged

### Requirement: TASK-LIFE-08 Reopen and complete again

Reopening a completed ordinary task SHALL make it open and remove its completion time. Reopening an open task SHALL succeed without changing it. A later completion SHALL record a new time. Color and goal snapshots follow `TASK-COLOR-09`.

#### Scenario: Reopening
- **GIVEN** the user completed a task at T1
- **WHEN** the user reopens it
- **THEN** the task is open without a completion time and its other details are unchanged

#### Scenario: Repeating the reopening
- **GIVEN** the user reopened a task
- **WHEN** the user reopens it again
- **THEN** the request succeeds and the task, including its update time, is unchanged

#### Scenario: Completing after reopening
- **GIVEN** the user completed a task at T1 and reopened it
- **WHEN** the user completes it at T3
- **THEN** a fresh read shows T3 as the completion time and T1 is no longer shown

### Requirement: TASK-LIFE-09 A task is private to its owner

Only the owner SHALL be able to read or change a task. For any other user, the response SHALL match the response for a task that does not exist, apart from the task ID repeated from the request.

#### Scenario: Reading another user's task
- **GIVEN** user B knows the ID of user A's task
- **WHEN** user B opens it through MCP or the Tasks HTTP API and lists all tasks
- **THEN** the MCP response matches a missing task, HTTP returns 404 and the list does not contain it

#### Scenario: Changing another user's task
- **GIVEN** user B knows the ID of user A's completed task
- **WHEN** user B tries to change its title, deadline, focus date and importance, and to complete and reopen it
- **THEN** each response matches the response to the same request for a missing task, apart from the repeated task ID
- **AND** user A reads exactly the same task as before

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

### Requirement: TASK-LIFE-11 Reject creation in an archived list

If a new ordinary task is given one of the user's archived lists, the system SHALL reject the request, report that the list is archived and create nothing. Creation in that list SHALL work again once the list is unarchived. Tasks that are already in an archived list SHALL stay readable and changeable. Another user's archived list SHALL be treated as a missing list, as in TASK-LIFE-03.

#### Scenario: Archived list
- **GIVEN** the user archived one of their lists
- **WHEN** the user tries to create a task in it
- **THEN** the response reports that the list is archived
- **AND** the number of tasks stays the same and the list is still archived

#### Scenario: After unarchiving
- **GIVEN** creating a task was rejected because its list was archived
- **WHEN** the user unarchives the list and repeats the request
- **THEN** exactly one task with that title exists, and it is in that list

#### Scenario: Other lists stay available
- **GIVEN** the user archived one of their lists
- **WHEN** the user creates one task in Inbox and one in another active list
- **THEN** both tasks are created in the chosen lists

#### Scenario: Tasks already in the list
- **GIVEN** a list contained an open task with a description and a deadline when the user archived it
- **WHEN** the user reads the task
- **THEN** its details and its list are the same as before archiving
- **WHEN** the user changes its title and then completes it
- **THEN** both requests succeed, and a fresh read shows the new title, the completed status and the same list

#### Scenario: Another user's archived list
- **GIVEN** an archived list exists only in user A's data
- **WHEN** user B tries to create a task with that list ID
- **THEN** the response matches the response for a missing list, apart from the list ID repeated from the request
- **AND** neither user has a new task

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
