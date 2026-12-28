# Spec Delta

## ADDED Requirements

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
