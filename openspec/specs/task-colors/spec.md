# task-colors Specification

## Purpose

Users can mark tasks that move them toward a goal or help them maintain what they have achieved. For each completion, they can see the color and goal link recorded at the time.

## Requirements

### Requirement: TASK-COLOR-01 Four states and quick capture

Each task SHALL have one of four states. Undecided defers the decision, Green indicates progress, Red indicates maintenance, and Not classified records an explicit choice to leave the task unclassified. Users can choose any state with or without a linked goal.

#### Scenario: Tasks that predate the upgrade
- **GIVEN** the user had an open task, a completed task and a recurring series before the upgrade
- **WHEN** the user views them after the upgrade
- **THEN** all three are currently Undecided and retain their goal links, statuses and dates

#### Scenario: Capture without a choice
- **WHEN** the user quickly captures “Renew the domain” without specifying a color
- **THEN** the system saves the task as Undecided without asking about color or inferring a classification from the title

#### Scenario: Opting out and reconsidering
- **WHEN** the user explicitly selects Not classified for a task with no goal and opens its card again
- **THEN** the card shows Not classified
- **WHEN** the user selects Undecided
- **THEN** the opt-out is cleared and the task still has no goal

### Requirement: TASK-COLOR-02 Explicit choices through chat and MCP

The system SHALL accept an explicit choice when creating or editing a task through MCP or a chat mode with the appropriate permissions. Task read tools SHALL return the current classification. A suggestion or discussion alone does not authorize a write.

#### Scenario: Assigning a color without a goal
- **WHEN** the user asks a chat mode with edit permissions to create a green task called “Conduct an interview” without a goal
- **THEN** Tasks and both the MCP list and detail responses show a green task with no linked goal

#### Scenario: Explicit changes
- **GIVEN** the user has a green task linked to a goal
- **WHEN** the user selects Red, Not classified and Undecided in sequence through MCP
- **THEN** after each request, fresh reads in chat and Tasks show the latest choice and the original goal

#### Scenario: Discussion without a command
- **WHEN** the user asks whether “Renew the domain” should be a red task
- **THEN** the discussion leaves the task color unchanged

#### Scenario: Creation through delegated planning
- **WHEN** the user asks Global Planning to create a green task called “Conduct an interview” in the selected list
- **THEN** the new task is green
- **WHEN** the user asks to break work into tasks without mentioning color
- **THEN** all newly created tasks are Undecided and existing tasks retain their colors

### Requirement: TASK-COLOR-03 Color is independent of other fields

Changing the color SHALL preserve all other user fields. A request that omits a new state SHALL preserve the previous color, including an explicit opt-out. List color and task importance are independent of classification. Choosing a color preserves the task's update timestamp and its position in the results under the same filters if it still matches them.

#### Scenario: Editing with an older client
- **GIVEN** a green task has a goal, a deadline and a focus date
- **WHEN** a client without color support changes the title, importance, deadline, focus date, list and goal link
- **THEN** the changes take effect and the task stays green

#### Scenario: Explicitly resetting a color
- **WHEN** the user selects Undecided for an important red task
- **THEN** the title, description, list, goal, importance, deadline, focus date and status remain unchanged

#### Scenario: Ordering while classifying tasks in sequence
- **GIVEN** the All results include three tasks without focus dates
- **WHEN** the user changes the color of the last one and reloads the page
- **THEN** the three tasks retain their order and the edited task retains its update timestamp

#### Scenario: Changing color while Weekly Review is open
- **GIVEN** an open Weekly Review shows an ordinary task
- **WHEN** the user changes its color in Tasks and then completes it from that review without refreshing
- **THEN** the system accepts the completion and records the new color in the snapshot

#### Scenario: Task in an archived list
- **GIVEN** the user can view a task in an archived list
- **WHEN** the user selects Red for that task
- **THEN** the system saves the color, the list stays archived and all other fields remain unchanged

#### Scenario: Restoration
- **WHEN** a task marked Not classified moves to Trash and is restored
- **THEN** it retains the Not classified state

### Requirement: TASK-COLOR-04 Filter tasks by current state

Tasks SHALL offer All and each of the four states. The filter works together with goal, list, context, status, importance and search. Totals and pagination cover the entire matching set. Completed tasks use their current color.

#### Scenario: Combining filters
- **GIVEN** the selected goal and list have 26 open green tasks, one open red task and one more green task that is complete
- **WHEN** the user selects open green tasks with a page size of 25
- **THEN** there are 26 matches, with 25 on the first page and one on the second, and the completed task is absent

#### Scenario: Separate filters for the two states without a color
- **GIVEN** the list contains only two tasks, the first awaiting a decision and the second explicitly excluded from classification
- **WHEN** the user selects Undecided, Not classified, Red and All in sequence
- **THEN** the results show the first task, the second task, an empty result with a total of zero, and both tasks, respectively

### Requirement: TASK-COLOR-07 Manual selection in Tasks

Users SHALL be able to open a menu from the indicator in a task row or card, select any of the four states and save it immediately. Users can distinguish states without relying on color. The English labels are Undecided, Green, Red and Not classified. The control supports mouse, touch and keyboard input.

#### Scenario: Changing the selection from the row and card
- **WHEN** the user opens the row menu, selects Green and opens the card
- **THEN** the Green label is accessible in both places
- **WHEN** the user selects Red in the card using the keyboard and reloads the page
- **THEN** both places show the saved red color

#### Scenario: A task no longer matches the filter
- **GIVEN** the Undecided filter shows one task
- **WHEN** the user changes its color to green
- **THEN** the results are empty, the total is zero and the same task appears in the green group

#### Scenario: Cancellation and failure
- **WHEN** the user closes the menu without choosing a state
- **THEN** the state stays the same and the client sends no update
- **WHEN** the server rejects the next write attempt
- **THEN** the interface reports an error and does not present the rejected choice as saved

### Requirement: TASK-COLOR-08 Color of a recurring series

All occurrences in a series SHALL share one current state. When a schedule changes or a series resumes, the successor inherits its predecessor's state. Subsequent edits to either series are independent.

#### Scenario: Current series color
- **WHEN** the user selects Green for a weekly series with three upcoming occurrences
- **THEN** the Tasks filter returns one green series and there is no separate current color selection for each date

#### Scenario: Schedule changes and resumption
- **GIVEN** the user explicitly opted out of classifying a series
- **WHEN** the user changes its schedule by creating a successor or resumes an ended series
- **THEN** the successor is also Not classified
- **WHEN** the user changes the successor's color to red
- **THEN** the predecessor retains the explicit opt-out

### Requirement: TASK-COLOR-09 Completion snapshot for an ordinary task

When an ordinary task first transitions to completed, the system SHALL record its current classification and goal ID or absence of a goal alongside the completion time. The snapshot is available when reading the completed task through HTTP, MCP and chat. In V1.1 the Tasks card shows only current values. Retrying the command or editing current fields preserves the snapshot.

#### Scenario: Changing color and goal after completion
- **GIVEN** the user completed a green task linked to goal A
- **WHEN** the user changes it to red, moves it to goal B and repeats the completion command
- **THEN** reading the task shows Red and B as current values and Green and A at completion with the original timestamp
- **AND** the task matches the Red filter in Tasks

#### Scenario: Completion without a goal
- **WHEN** the user completes an Undecided or Not classified task without a goal and then links it to a goal
- **THEN** the completion snapshot explicitly records the original state and the absence of a goal

#### Scenario: Reopening
- **GIVEN** the user completed a green task linked to goal A on Monday
- **WHEN** the user reopens the task on Tuesday
- **THEN** the completion time and snapshot are absent and the task retains its current fields
- **WHEN** the user completes it on Friday as a red task linked to goal B
- **THEN** only Friday's completion remains, with Red and goal B

### Requirement: TASK-COLOR-10 Snapshot for an individual occurrence

The system SHALL record the source series' color and goal separately for each completed occurrence, identified by series and original date. This rule also applies in Weekly Review. Retrying the command preserves the original result. Skipping or cancelling an occurrence or administratively closing a series creates no completion snapshot.

#### Scenario: Two completions with different colors
- **GIVEN** the first occurrence was completed through MCP with Green and goal A
- **WHEN** the user changes the series to Red and goal B and completes the second occurrence in Weekly Review
- **THEN** the first completion shows Green and A and the second shows Red and B
- **AND** repeating the completion command for the first occurrence preserves its time, color and goal

#### Scenario: Correcting a skipped occurrence
- **GIVEN** a previously skipped date has no completion snapshot yet
- **WHEN** the user records an actual completion with a permitted time in the past
- **THEN** the system saves the specified time, the original occurrence date and the state of the source series at the time of recording

#### Scenario: Ending a series
- **WHEN** the user closes a series with one completed, one cancelled and one skipped occurrence
- **THEN** exactly one completion snapshot is available and neither the series itself nor the two uncompleted occurrences have snapshots

### Requirement: TASK-COLOR-11 Missing historical data

The system SHALL distinguish a completion that predates snapshots from a recorded Undecided state and from a completion without a goal. The system SHALL NOT infer historical values for older completions from current fields.

#### Scenario: Upgrading with existing history
- **GIVEN** an ordinary task and an individual occurrence were completed before the upgrade
- **WHEN** the user changes their current colors and goals after the upgrade
- **THEN** the original completion times remain intact, the snapshot data is marked as missing and current values are never substituted

### Requirement: TASK-COLOR-12 Security and compatibility

The system SHALL validate the selected state and the user's permissions for the specific task. Requests with legacy parameters retain their previous behavior. Invalid requests SHALL NOT partially modify data or disclose another user's tasks.

#### Scenario: Invalid value
- **WHEN** a client tries to save Blue through HTTP or MCP or use it in the Tasks filter
- **THEN** HTTP returns 400, MCP returns an error and the state and history remain unchanged

#### Scenario: User isolation
- **GIVEN** a task and an occurrence fact belong to user A
- **WHEN** user B supplies their identifiers to read a snapshot or change a color
- **THEN** the response matches the response for a missing record and user A's values remain private and unchanged

#### Scenario: Task in Trash
- **WHEN** the user tries to change the current color of a task in Trash
- **THEN** the system rejects the operation and restoring the task preserves the original state and any existing snapshot
