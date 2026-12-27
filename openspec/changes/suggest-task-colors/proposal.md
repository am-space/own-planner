# Proposal

## Why

The OwnPlanner owner requested this change. In V1.1 users can only choose task colors manually, so most tasks remain Undecided. In V1.2 the assistant helps users decide during planning and shows which goals lack a step toward progress.

## What Changes

- After presenting a daily plan in Day Work or a weekly plan in Week Planning, the assistant suggests colors for Undecided tasks in the period. Show one group of up to five tasks, with a brief reason for each suggestion.
- Users can accept all or some suggestions, correct them, opt out of classification or defer the review. Save colors only after the user replies.
- Preserve any choice the user has made elsewhere since the suggestion.
- Within a conversation, the assistant only revisits a suggestion on request.
- During weekly planning and on request, the assistant can see whether each active goal has an open green step and whether that step is scheduled. It suggests an appropriate action.
- Weekly Review shows current task colors on the page, in chat and in Telegram.

V1.3 covers reviewing past completions in Reflection, counters in Goals and historical corrections. V2 covers goal types. Suggestions in Tasks outside chat, database storage of suggestions and a mandatory share of green tasks are also out of scope. TASK-COLOR-05 remains reserved for V1.3.

## Capabilities

### New Capabilities

### Modified Capabilities

- `task-colors` adds [color suggestions during planning, green steps for goals and colors in Weekly Review](specs/task-colors/spec.md). V1.1 requirements remain unchanged.

## Impact

The change affects chat instructions and local conversation state, the condition for saving a color, work queries for a period, shared MCP tools, the Weekly Review report and page, and the Telegram `/review` response. All contract extensions are additive. The database schema and settings stay the same.
