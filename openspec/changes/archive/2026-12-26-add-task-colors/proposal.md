# Proposal

## Why

At the OwnPlanner owner's request, V1.1 lets users distinguish tasks that move them toward a desired outcome from tasks that maintain what they have achieved. To ensure future reports reflect the work performed, we need to start recording the color and goal link at each completion now.

## What Changes

- Introduce four task states. Green helps the user make progress, Red helps prevent a loss, Undecided defers the decision and Not classified records an explicit opt-out.
- Let users select a state in a task row or card in Tasks, through MCP or by explicit request in chat. Keep quick capture free of extra questions.
- Filter Tasks by current state alongside the existing filters.
- Use one color for the entire series. When the schedule changes, the successor inherits the previous series' current state.
- Record the color and goal when an ordinary task or individual occurrence is completed. Reopening an ordinary task clears the snapshot. Later edits to current properties preserve history.
- Limit V1.1 to manual selection and data capture. The snapshot is available through HTTP, MCP and chat. The Tasks card omits it. V1.2 covers AI suggestions and analysis of active goals. V1.3 covers analytics, working with history in Reflection and statistics in Goals. Goal types remain in V2.

The original pilot plan included two goal scenarios. Keep their IDs in the backlog. TASK-COLOR-06 covers finding the next step in V1.2. TASK-COLOR-05 covers counts and navigation from Goals in V1.3.

## Capabilities

### New Capabilities

- `task-colors` covers [task classification, inheritance and completion snapshots](specs/task-colors/spec.md).

### Modified Capabilities

## Impact

This change affects the task and occurrence fact models, application operations, the per-user SQLite database, planner reads, HTTP, shared MCP tools, chat and the React Tasks screen. It requires a user data migration, compatible contract extensions and checks of all completion paths, including Weekly Review. Existing reports retain their current rules until a separate change.
