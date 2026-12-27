# Spec Delta

## ADDED Requirements

### Requirement: TASK-COLOR-06 Green steps for active goals

For each active goal, the system SHALL distinguish between having no open tasks, having no open green tasks and having a green step that is unscheduled for the period. Count accessible unfinished tasks outside Trash and archived lists, counting each series once. A step is scheduled if the task's focus date or a pending occurrence of the series falls within the period. The existing indicator for a missing next step retains its meaning.

#### Scenario: Only red tasks remain
- **GIVEN** an active goal has one green and two red open tasks
- **WHEN** the user completes the green task and asks to see goals without a green step
- **THEN** the response includes the goal and its no-open-tasks indicator is false
- **WHEN** the user reopens that task and repeats the request
- **THEN** the response omits the goal

#### Scenario: Deadline without a focus date
- **GIVEN** the goal's only green task is due on Friday of this week and has no focus date
- **WHEN** the user plans the week
- **THEN** the assistant names the existing task, suggests choosing a day for it and creates no new task
- **WHEN** the user selects Thursday and repeats the request
- **THEN** the step appears as scheduled and the deadline remains unchanged

#### Scenario: Recurring series
- **GIVEN** a goal has one green weekly series with a pending occurrence this week
- **WHEN** the user plans this week
- **THEN** the goal has one open green task and the step is scheduled

#### Scenario: Inaccessible tasks and inactive goals
- **GIVEN** the only green task for active goal A is in an archived list and goal B is paused
- **WHEN** the user asks to see goals without a green step
- **THEN** the response includes A, omits B and leaves the colors and links of B's tasks unchanged

### Requirement: TASK-COLOR-13 Color suggestions during planning

When the user asks to plan a day in Day Work or a week in Week Planning, the system SHALL show one group of color suggestions after the plan if there are eligible tasks. Quick capture, opening a chat and unrelated requests do not trigger suggestions. In other modes the assistant does not suggest colors on its own initiative.

#### Scenario: Daily plan after quick capture
- **GIVEN** the user captured “Interview a customer” and “Renew the domain” for today in Day Work without any questions about color
- **WHEN** the user asks to plan the day
- **THEN** the plan appears first, followed by one group with a suggestion and a short reason for each task, and both tasks retain their current colors

#### Scenario: Nothing to suggest
- **GIVEN** every task for the week has a color or an explicit opt-out
- **WHEN** the user asks to plan the week
- **THEN** the response includes a plan without a question about color

#### Scenario: Unrelated requests
- **WHEN** the user opens a chat, captures a task, completes a task or asks what remains for today
- **THEN** the assistant offers no color suggestions

#### Scenario: Explicit request in General
- **WHEN** the user asks General for help choosing colors for this week's tasks
- **THEN** the assistant shows a group of suggestions under the same rules
- **WHEN** the user asks General for a weekly plan without mentioning color
- **THEN** the assistant offers no color suggestions

### Requirement: TASK-COLOR-14 Confirmation of suggestions

The system SHALL change the color of a task in a suggestion only after the user makes an explicit choice in a subsequent message. General consent applies to the most recently displayed group. If the reply is ambiguous, the assistant asks for clarification. Only the current color of the selected tasks changes.

#### Scenario: Partial selection
- **GIVEN** the assistant has shown a group of three tasks
- **WHEN** the user accepts the first suggestion, specifies a different color for the second and defers the third
- **THEN** the system saves the user's two choices, the third task remains Undecided and all focus dates, deadlines and goals stay the same

#### Scenario: Accepting all suggestions
- **GIVEN** the assistant has shown one group and made no other suggestions
- **WHEN** the user replies “Apply”
- **THEN** the system saves all suggestions in the group and the assistant lists the updated tasks

#### Scenario: Ambiguous consent
- **GIVEN** the assistant's last response suggested colors for three tasks and rescheduling a fourth
- **WHEN** the user replies “Yes”
- **THEN** the assistant asks what to apply and the data stays unchanged

#### Scenario: Opting out of classification
- **WHEN** the user replies “Don't classify the second one”
- **THEN** the second task becomes Not classified and the others await a decision

#### Scenario: Attempting to save without a reply
- **WHEN** the model tries to save a suggested color in the same response that presents the suggestion
- **THEN** the system rejects the write and the task remains Undecided

#### Scenario: Suggestion for a series
- **GIVEN** the group includes a weekly series with two occurrences in the period
- **WHEN** the assistant shows the group
- **THEN** the series appears once with an explanation that the choice applies to the entire series

### Requirement: TASK-COLOR-15 Conversation memory for suggestions

Within a conversation, the system SHALL exclude tasks already shown in a group from further proactive suggestions. Memory survives history compaction and repeated requests for a plan. Starting a new conversation or switching modes resets it. An explicit opt-out recorded as Not classified persists across resets. The system does not store suggestions in the database.

#### Scenario: Repeating a request for a plan
- **GIVEN** a group contained two tasks and the user replied “Later”
- **WHEN** a third task appears for the same day and the user asks for the plan again
- **THEN** the assistant suggests only the third task

#### Scenario: No reply
- **GIVEN** the assistant showed a group and the user moved on to another topic
- **WHEN** the user asks for a plan again in the same conversation
- **THEN** the assistant skips those tasks and their colors remain unchanged

#### Scenario: Explicit request to revisit suggestions
- **GIVEN** the user deferred decisions on two tasks
- **WHEN** the user asks to revisit the deferred color suggestions
- **THEN** both tasks appear again

#### Scenario: Resetting memory
- **GIVEN** the user deferred one task and selected Not classified for another
- **WHEN** the user switches modes or starts a new conversation and asks to plan the same period
- **THEN** only the deferred task is eligible for a suggestion

#### Scenario: Failure before display
- **GIVEN** the response containing a suggestion failed before the user saw it
- **WHEN** the user repeats the request
- **THEN** those tasks remain eligible for suggestions

### Requirement: TASK-COLOR-16 Protection against stale suggestions

Before saving an accepted suggestion, the system SHALL check as part of the same write operation that the task is open, accessible, outside Trash and archived lists, and still Undecided. If the check fails for a task, the system leaves it unchanged and saves the other eligible choices. The assistant lists the skipped tasks separately and explains why. Requests without this check retain their previous behavior.

#### Scenario: Color selected in another window
- **GIVEN** the assistant suggested Red for two tasks
- **WHEN** the user selects Green for the first task in Tasks and then replies “Apply” in chat
- **THEN** the first task stays green, the second turns red and the assistant reports that the first already has a different color

#### Scenario: Tasks become unavailable
- **GIVEN** the assistant suggested colors for three tasks
- **WHEN** one task is completed, another moves to Trash, the third task's list is archived and the user replies “Apply”
- **THEN** all three tasks remain unchanged and the completed task retains its completion snapshot

#### Scenario: Direct command
- **WHEN** the user asks to make a green or completed task red without a prior suggestion
- **THEN** the system saves the color under the V1.1 rules

#### Scenario: Another user's task
- **WHEN** user B supplies the ID of user A's task with an expected color check
- **THEN** the response matches the response for a missing task and user A's task remains unchanged

### Requirement: TASK-COLOR-17 Color in Weekly Review

Weekly Review SHALL show the current color of each task in the remaining tasks list on the page and in the chat response. Telegram appends Green, Red or Not classified to the title and omits the label for Undecided. Review membership, order, counts and pagination stay the same. Viewing the review leaves data unchanged.

#### Scenario: Green task carried over
- **GIVEN** a green task remains unfinished from last week
- **WHEN** the user opens Weekly Review
- **THEN** the Green label and a carryover indicator appear next to it and its focus date stays the same

#### Scenario: Highlighting green tasks
- **GIVEN** the review includes green and red tasks carried over from a previous week
- **WHEN** the user asks in chat which green tasks to bring back into the plan
- **THEN** the assistant names the green tasks and suggests options
- **WHEN** the user asks to move one of them to Tuesday
- **THEN** only that task's focus date changes

#### Scenario: Preserving selection rules
- **GIVEN** an open review contains tasks in all four states
- **WHEN** the user changes one task's color and refreshes the review
- **THEN** the task list, order and totals stay the same and the edited task shows its new color

### Requirement: TASK-COLOR-18 Mode permissions and compatibility

Suggestions and goal state information SHALL NOT expand write permissions. Reflection, System Analysis, direct Global Planning and the task planning agent neither suggest nor choose colors on their own. Existing HTTP, MCP and chat requests retain their parameters and response semantics. New fields and parameters are additive.

#### Scenario: Modes without suggestions
- **WHEN** the user asks Reflection, System Analysis or Global Planning to suggest and save a task color
- **THEN** the assistant may discuss the question and the task color remains unchanged

#### Scenario: External client
- **WHEN** an external MCP client calls existing tools without the new parameters
- **THEN** results match V1.1 and the MCP tool list exposes no conversation state

#### Scenario: User isolation
- **GIVEN** users A and B have goals and tasks
- **WHEN** A requests goal states or work for a period
- **THEN** the response contains only A's data

### Requirement: TASK-COLOR-19 Action based on goal state

During weekly planning and when asked about goals, the system SHALL suggest an action appropriate to the state of each goal's open tasks. Viewing the state and receiving a suggestion leave data unchanged.

#### Scenario: No open tasks
- **GIVEN** an active goal has no open tasks
- **WHEN** the user plans the week
- **THEN** the assistant suggests defining a next step based on the goal's description and metric

#### Scenario: Decision pending
- **GIVEN** a goal has open Undecided tasks and no green tasks
- **WHEN** the user plans the week
- **THEN** the assistant first suggests colors for those tasks, including undated ones, skipping tasks already shown in the conversation

#### Scenario: Maintenance only
- **GIVEN** a goal's open tasks include red tasks and no green or Undecided tasks
- **WHEN** the user plans the week
- **THEN** the assistant explains that the marked tasks maintain the result and suggests a step toward further progress

#### Scenario: Explicit opt-out for every task
- **GIVEN** all open tasks for a goal are marked Not classified
- **WHEN** the user plans the week
- **THEN** the assistant offers no color suggestions and draws no conclusions about the nature of the work

#### Scenario: A green step exists
- **GIVEN** goal A has a green task without a focus date and goal B has a green task with a focus date this week
- **WHEN** the user plans the week
- **THEN** the assistant suggests choosing a day for A's task, shows B's scheduled step and suggests no new tasks

#### Scenario: Discussion without writes
- **WHEN** the user reviews goal states without choosing an action
- **THEN** tasks, focus dates, goal statuses and metrics remain unchanged

### Requirement: TASK-COLOR-20 Task selection for suggestions

The system SHALL suggest only Green or Red and only for open Undecided tasks with a focus date, deadline or pending occurrence in the period. When reviewing a goal without a green step, its tasks outside the period are also eligible. Give a brief reason for each suggestion based on the task's purpose and goal. Deadlines, importance and list color do not justify a suggestion. A group contains at most five tasks.

#### Scenario: More than five tasks
- **GIVEN** eight Undecided tasks with a clear purpose are planned for the week
- **WHEN** the user asks to plan the week
- **THEN** the assistant suggests colors for five tasks and mentions that other tasks still await a decision
- **WHEN** the user asks to see the rest
- **THEN** the assistant suggests colors for the remaining three

#### Scenario: A task without a goal and an unclear task
- **GIVEN** today's tasks include “Renew the domain” without a goal and “Figure it out” without a description
- **WHEN** the user asks to plan the day
- **THEN** the first task may appear in the group and the second receives no suggestion and remains unchanged

#### Scenario: Task outside the period
- **GIVEN** an Undecided task was due yesterday and has no focus date
- **WHEN** the user asks to plan today
- **THEN** the assistant may mention that the task is overdue but offers no color suggestion for it
