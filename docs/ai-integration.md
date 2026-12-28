# AI Integration & MCP Workflow

OwnPlanner integrates with the Google Gemini API to provide an intelligent conversational interface capable of invoking local application behaviors through the Model Context Protocol (MCP).

## Core Components

1.  **AI Provider**: Google Gemini via `Mscc.GenerativeAI`.
2.  **Web Server / Console Orchestrator**: The host application that manages the conversation state, context window, and tool definitions.
3.  **Direct tool adapter**: The web server executes planner MCP-style tools in-process via `DirectToolMcpAdapter`, resolving tool implementations from its own dependency injection container and authenticated user context.
4.  **MCP StdioApp**: A separate command-line application (`OwnPlanner.Mcp.StdioApp`) kept for stdio-based hosts such as the console tooling.
5.  **MCP HTTP endpoint**: The web server also exposes `/mcp` over Streamable HTTP for external MCP clients, authenticated with a dedicated bearer scheme. The MCP v2 transport is explicitly stateless because OwnPlanner's tools are request-scoped and do not use subscriptions or server-to-client requests. Initialize-based clients remain supported without a server-issued session ID.

The web host constructs its Gemini adapter through `IChatAdapterFactory`. Production resolves
`GeminiChatAdapterFactory`; deterministic browser tests replace only this composition boundary while
leaving planning, MCP execution, tenant resolution, and persistence real. See
[`testing.md`](testing.md) and [ADR-0008](adr/0008-deterministic-browser-e2e-testing.md).

## The Chat Workflow (Tool Calling)

When a user submits a prompt, the system executes the following loop:

1.  **Request**: The user's input is received via the React UI, private Telegram bot, or CLI.
2.  **LLM Prompting**: The Backend Web Server wraps the underlying conversation history and attaches a dynamic list of available MCP tool definitions.
3.  **Generation & Tool Request**: Gemini responds. If the LLM determines it needs data or needs to perform an action, it pauses generation and emits a `FunctionCall` (Tool Call) request.
4.  **Tool Invocation**:
    *   The Web Server intercepts the `FunctionCall`.
    *   It resolves the matching tool implementation from DI and executes it directly for the authenticated user.
5.  **Execution**: The tool logic interacts with the user's specific SQLite database through the web server's per-user database wiring.
6.  **Tool Response**: The result (JSON or text) is returned to the chat orchestration layer in-process.
7.  **Resumption**: The Web Server appends the tool result to the conversation history and calls Gemini again so it can synthesize a final response for the user.
8.  **Final Output**: Gemini produces natural language text based on the tool result, which is streamed or returned back to the UI.

## General initial context report

`general_report_get` is read-only; optional `calendarPeriod` adds a separate user-calendar summary.
`GeneralReportReader` reads the host-bound
user database in one transaction without loading descriptions or note bodies. Application's
`GeneralReportBuilder` owns the deterministic composition rules. The shared MCP handler is
registered in-process, over HTTP MCP and in the stdio host.

The original UTC fields retain these contracts even when local data is requested:

| Section | Contract |
|---|---|
| Time | `asOfUtc`, `timeZone: UTC`, `todayDate`, `upcomingStartDate` (tomorrow), and `upcomingEndExclusiveDate` (today + 8 days). All windows are half-open UTC calendar windows. |
| Today | Exact count of eligible tasks with focus date in today, current completed count within that set, and at most five remaining task IDs. Completion means current state, not completion events today. |
| Commitments | Incomplete tasks in three disjoint due-date buckets: before today (overdue), today, and [tomorrow, today + 8 days). A deadline earlier today stays in due-today. Up to three nearest deadlines across these buckets. |
| Inbox | Unreviewed captures are notes currently in the non-archived system Inbox note list, regardless of age or pin status; this is a membership proxy, not a recorded review event. Unscheduled tasks are incomplete eligible tasks in the system Inbox with both focus and due dates absent. |
| Direction | Exact active-goal count and exact linked-goal count; at most three active goals linked to today's focus tasks (including currently completed ones), or incomplete tasks due today/in the upcoming window. Overdue-only and unlinked goals do not enter this sample. |
| Scope | Exclude trashed tasks and tasks in archived lists; missing-list tasks remain eligible, matching other reports. Each task sample group exposes exact total, limit and truncation flag. Direction exposes linked total, limit and truncation flag. |

`tasks` is a shared sample table: references from Today and Commitments resolve to a single entry,
so a task appearing in both sections has only one full sample. Maximum eight task and three goal
samples; titles are capped at 80 UTF-16 code units without splitting surrogate pairs, with
`titleTruncated` flags. Samples contain IDs for targeted retrieval. Tasks sort by earliest due date, then earliest focus date (absent dates last),
then ID. Goals sort by ordinal full title, then ID. Counts do not depend on sample truncation.
Representative fixtures target about 600–1,000 tokens using a rough character/4 diagnostic; actual
tokenization varies by model and text. Fixed field/sample limits are the enforceable output bound.
The reader projects all eligible task metadata for exact counts, so database work still scales with
planner size. No user timezone or historical completion timeline is inferred.

General preloads `calendarPeriod=thisWeek`. The separate `calendar` section gives local today and
requested-period counts/samples; the original UTC and rolling-window fields above keep their meanings.
Every turn receives fresh clock/calendar metadata, and new date-scoped requests retrieve fresh reports.
See [user calendar](user-calendar.md), [ADR-0021](adr/0021-general-default-chat.md) and
[ADR-0029](adr/0029-shared-user-calendar.md).

General broad attention requests use fresh `general_attention_get` data, organized today-first with
current-week focus plans, future commitments and overdue deadlines. The existing thisWeek preload
adds `calendar.attention`, but remains a dated snapshot. Named-section pages retrieve all matching
tasks with exact counts and bounded reason-annotated samples; explicitly day-scoped attention uses
section=today. See [General attention](general-attention.md) and
[ADR-0030](adr/0030-general-week-attention.md). These reads do not open a weekly review or mutate tasks.

## Clearing task deadlines

Use `taskitem_update` with `id` and `clearDueAt: true` to remove a deadline. The optional flag
is false by default. Clearing takes precedence over any supplied `dueAt`, including an invalid
string; ordinary invalid nonempty dates still return an error before any task mutation.
Omitted/null `dueAt` without clearing leaves the deadline unchanged; valid dates set or replace it.
Clearing does not alter the planned focus date or other fields unless independently requested.

The shared handler serves in-process chat, HTTP MCP and stdio. Full task responses and subsequent
`taskitem_get` reads explicitly include `dueAt: null` when absent, including the direct adapter;
compact task-list responses still omit null fields. General's task-management skill and Task
Planning execution use the explicit flag and confirm removal from the tool result. Proposal and
read-only modes cannot write. Refresh deadline reports after clearing; prior reports are snapshots.
There is no separate HTTP task-update endpoint or client deadline editor, and no database migration.
See [ADR-0023](adr/0023-explicit-task-deadline-clearing.md) and `TASK-LIFE-05` and `TASK-LIFE-06` in the
[task lifecycle specification](../openspec/specs/task-lifecycle/spec.md).

`taskitem_create` rejects an invalid nonempty `dueAt` with the same error as `taskitem_update` and
creates nothing. Omitted, null and empty-string values create a task without a deadline. See
`TASK-LIFE-10` in the same specification.

Full task results include `dueAtIsDateOnly`. It is true when the deadline was given as a plain date
such as `2026-10-05`, without a clock time or an offset. The tool descriptions ask for a plain date
when the user gave no time. `dueAt` still returns midnight UTC for it. Compact lists and reports do
not include the field. See `TASK-LIFE-12` and [the calendar guide](user-calendar.md#dates-on-planner-cards).

## Creating tasks in archived lists

`taskitem_create` rejects an archived list with `TaskList <id> is archived` and creates nothing. This
applies to in-process chat, HTTP MCP and stdio. Tasks already in the list can still be read and
changed, and creation works again after `tasklist_unarchive`. See `TASK-LIFE-11` in the
[task lifecycle specification](../openspec/specs/task-lifecycle/spec.md).

## Dynamic chat skills

General is the default for new web/API and console chats, web resets and missing frontend mode
values, and newly linked Telegram accounts. Explicit mode selections remain in force; persisted
Telegram selections also survive `/new`. All six modes are selectable, including Day Work.
General discusses exploratory ideas before writing and does not automatically switch modes.

Its compact baseline is `calendar_period_get`, `general_report_get`, `general_attention_get`, `datetime_get_current`,
`weekly_review_offer`, `skill_load`,
`task_planning_agent_call`, and `search_agent_call`, alongside the compact skill catalog. Both
agents are directly callable from the first request. Only the General report is preloaded on
initialization or mode entry. The dated snapshot is labeled as initial context, does not trigger an
automatic briefing, and is not appended again on ordinary turns or compaction. The assistant uses
targeted reads after mutations and fresh named-period reports for new date-scoped requests. Lightweight
calendar metadata refreshes every turn outside replayed history. General starter prompts invite
exploration, capture, and attention review. Specialized modes retain their original tools and purpose.

`ChatSkillRegistry` in Application defines six trusted skills:

| Identifier | Purpose |
|---|---|
| `task_management` | Targeted task reads, edits, completion, reopening, recoverable Trash and restoration |
| `notes` | Targeted note retrieval, capture, editing and organization |
| `goals_organization` | Goals, contexts and task/note list structure |
| `weekly_planning` | Calendar-period workload, prioritization and scheduling guidance |
| `reflection` | Current-state reflection report, captures, retrospective notes and goal status |
| `strategic_review` | Read-only alignment and structural diagnosis |

The model receives a short catalog of skills permitted by the active mode. `skill_load` takes one
required string, `skillId`. Loading validates every referenced tool atomically, adds instructions to
the next Gemini request's trusted `systemInstruction`, and adds actual function declarations to its
`tools`. It does not query planner data. The tool response contains only `skillId` and
`status: "loaded_for_current_request"`; instructions never enter tool results or replayed history.
Unknown, denied and unavailable loads return short errors without activating partial capabilities.

Skills remain active through all model/tool rounds of one user request and reset before the next
user message. Repeated loads and overlapping declarations are deduplicated. A mode may configure
baseline skills that are reapplied to every request. The catalog and instructions are request
metadata; compaction, recovery and mode switches cannot retain loaded skill permissions. A failed
or cancelled turn also discards its skill state.

`ChatToolPolicy` distinguishes baseline declarations from the mode's maximum permitted tools.
`ChatSkillRuntime` checks both permissions and tool availability at execution. Read-only policies
use an explicit read allowlist, which excludes the task-writing agent. Every model response's batch
is authorized against the declarations present before that batch: requesting a skill load and one
of its newly available tools together does not authorize that tool, in either order. The model must
wait for the next round. Skill loads consume the same bounded tool-call rounds as other calls.

Skill state is local to one request, and planner calls still use the host's authenticated
`IMcpAdapter`. The web and Telegram paths use `DirectToolMcpAdapter`; the console's configured MCP
adapter invokes the same stdio handlers. Like the agent calls, `skill_load` and
`task_goal_link_choice` are chat-local capabilities, not public MCP server operations. Skills never accept tenant identifiers, database paths or code.
Permanent deletion of tasks, notes, goals, contexts and lists is excluded from General. Clearly authorized simple task changes use `task_management` directly. Ambiguous targets require
clarification; exploratory ideas invite discussion or proposal-only delegation. Multi-step planning
can delegate with execution authorization already expressed by the user; it does not require another
confirmation. Intent and routing are model instructions; declared permissions and proposal read-only
behavior are independently enforced in code.

Specialized modes compose operation groups through `ChatCapabilities`. Their original permissions
are retained, with additive daily-report, weekly-review, task goal-link and narrow capture capabilities
described below:

| Mode | Explicit baseline skills and additional capabilities |
|---|---|
| General | Eight compact baseline tools; six skills loaded on demand |
| Global Planning | Goals/organization, notes and strategic review; existing recovery, removal and delegation capabilities; focused task goal linking |
| Week Planning | Weekly planning and task management; existing task-list maintenance |
| Day Work | Daily execution read plus narrow task-read/progress groups, quick capture, goal reads and focused task goal linking; no full task skill or agents |
| Reflection | Reflection; direct capture-task creation and note movement, existing note-list maintenance and Search Agent |
| System Analysis | Strategic review with the independent read-only policy |

Full skills require every operation to fit the permission ceiling. Smaller internal groups avoid
broadening Day Work or Reflection. Baseline skills reapply instructions each request; a host missing
required tools omits that skill's instructions while retaining installed baseline tools. An explicit
load of an incomplete skill still fails atomically. No model-selected skill persists across turns.

See [ADR-0022](adr/0022-chat-capabilities-and-delegation.md) for the current architectural decision and measured scripted overhead.

## Adding a New Tool

To add a new planner tool to the AI:
1. Define the core logic in `OwnPlanner.Application`.
2. Wrap it as a tool definition and handler in `OwnPlanner.Mcp.Tools` so the web server and stdio host can both reuse it.
3. Add it to the appropriate mode permission list and, when needed, a curated skill. The adapter
   discovers its schema from the configured MCP host; discovery alone does not grant mode access.

## Task Trash tools

`taskitem_delete` is a backward-compatible recoverable operation: it moves an active task to Trash
and does not remove its stored task data. Trashed tasks are absent from normal task queries and all
planning reports. `taskitem_list_trash` returns the authenticated user's paged Trash contents, and
`taskitem_restore` restores a task only when its original task list still exists.

Permanent deletion is intentionally not an MCP tool. It is available only through the authenticated
web Trash flow after explicit user confirmation, and the Application service rejects permanent
deletion unless the task is already in Trash.

## Goal links for newly created tasks

General, Week Planning, Day Work and Global Planning delegation share Application's
`TaskGoalLinkGuidance`. An explicitly named goal is resolved and passed as `goalId` when creating the
task. Otherwise the assistant creates tasks unlinked, reads current active goals for relevant planning
work, and offers at most one short sentence suggesting a link. With several candidates it names at
most two or makes no suggestion. Batch creation and delegated plan decomposition produce one
combined suggestion for successful unlinked tasks. Urgent or clearly unrelated capture skips optional
goal reads and questions.

The user confirms the specific task-to-goal choice before `taskitem_link_goal` is called. A bare yes
to two alternatives requires clarification. Before an offer or decline reply, the model calls
chat-local `task_goal_link_choice` with
`action=offer`/`choices` (taskId/goalId pairs), or `action=decline`/`taskIds`. Application session state
retains pending choices and declined IDs independently of history summaries and trimming; re-offering
a declined ID is rejected. State is injected into permitted model requests and survives compaction,
failed-summary fallback and recovery. Explicit reset or session expiration clears it. Successful
links remove pending choices; failed links preserve them. The assistant can resolve names from the
retained IDs using existing reads. Suggestions never automatically link tasks or sweep existing unlinked work.

The focused shared tool takes required `taskId` and `goalId`, returning the existing task DTO or an
`error`. Application maps an atomic repository outcome: SQLite checks task/list availability, Active
goal status and conflicting associations together with a conditional update and task snapshot in one
write transaction. Only GoalId/UpdatedAt are written, and an identical active link is idempotent.
The web in-process adapter, HTTP MCP endpoint and stdio host expose the same handler and authenticated repositories.
General loads goal reads, linking and choice recording through `task_management`; Day Work adds
goal reads, focused linking and local choice recording, while Global Planning can apply confirmation
after delegated creation and record choices locally.
Reflection and System Analysis receive no additional goal-link writes.

Relevance and natural-language consent follow trusted model instructions. Deterministic tests cover
instruction delivery, scripted conversations, mutation validation and real web/Telegram tool and
database paths; they do not evaluate live Gemini matching quality. See
[ADR-0028](adr/0028-task-goal-link-suggestions.md) for the decision and limits.

## Delegated Agents

Global Planning and General expose the local `task_planning_agent_call` capability. It accepts a required
planning objective and optional `contextId` and `taskListId` scopes, `behavior` and `brief`.
`behavior` is `proposal` (mechanically read-only) or `execution` (authorized changes); omission retains
execution for compatibility with existing chat-local calls. Unknown values and wrong types fail before
scope lookups or specialist startup. The objective is limited to 2,000 UTF-16 code units.

The optional brief has `constraints` and `userDecisions` (at most eight nonblank strings each,
300 code units per string) and `entityReferences` (at most 16 objects: `kind` of `task`, `taskList`,
`goal` or `context`, a nonempty UUID `id`, optional `label` up to 120 code units). Oversized or invalid
briefs are rejected rather than truncated. Unknown brief fields are rejected; there is no history
field. Entity references supply context and never grant scope or tenant access. The parent selects
relevant context, and the specialist receives a bounded JSON object with objective, behavior, scopes
and brief. No user/tenant selector is added to the schema.

This capability is registered by the Gemini chat adapter rather than as a public MCP tool: the main planner decides what outcome
to delegate, while the specialist performs the bounded task decomposition in a fresh Gemini
session that receives no parent conversation history.

The Task Planning Agent uses the host's existing `IMcpAdapter`, so web execution continues through
the authenticated `DirectToolMcpAdapter` and its user-bound `AppDbContext`; console and stdio-backed
chat use their configured adapter. A provider-neutral `TaskPlanningMcpAdapter` wraps that adapter
for each invocation. It exposes a server-owned allowlist, rejects recursive agent calls and
reopen/restore/archive/permanent-delete operations, validates supplied scope IDs, and checks every
task or task-list read and write against the active scope. Execution retains the existing delegated
allowlist, including completing an active task and moving one to recoverable Trash. Proposal mode filters all mutation declarations and also
rejects every write in `TaskPlanningMcpAdapter.CallToolAsync`, even if the specialist invents a call.
It cannot recurse or call Search Agent. Both lifecycle mutations first resolve the target through
the authenticated adapter and prove it belongs to any context or task-list scope. The trusted
specialist instruction permits them only when the delegated objective explicitly expresses that
intent and identifies the target sufficiently; ambiguous targets are returned as unresolved
questions. Broad task queries that cannot be proven in scope are unavailable during scoped delegation.

Each invocation has a configurable tool-call-round limit (eight by default) and propagates cancellation through scope
validation and tool execution. Its structured result distinguishes status, a model summary,
execution-confirmed `actions`, warnings, unresolved questions, and additive `proposedPlan` steps.
Each proposed step has a description (1–500 code units) and optional task/list UUIDs; at most 20 steps
are accepted. Proposal results require a non-null string `summary`, bounded to 2,000 code units;
specialist warnings and questions are limited to eight 500-code-unit strings each. Model claims never populate `actions`. Steps are suggestions and never
automatically applied. A completed proposal returns `proposed`; malformed proposal output returns
`invalid_proposal` with no accepted steps. Round-limited proposals retain `limit_reached` but discard
malformed steps. Execution retains its legacy missing/null-summary fallback and confirmed actions.
Existing execution status values remain unchanged;
`limit_reached` and `failed` still distinguish incomplete delegations. Nested Gemini usage metadata contributes
to the parent turn's token totals when the provider supplies it. Failures are returned as safe
delegation results and do not reset the main conversation.

This differs from `search_agent_call`, which starts a separate tool-free Gemini session with Google
Search enabled and returns current factual information. Neither specialist can call itself or the
other specialist.

## Strategic Report Preloading

Global Planning and System Analysis preload `strategic_report_get` rather than retrieving broad
goal, context, list, task, and note collections. The additive, read-only tool is also available for
an explicit refresh; existing entity tools remain available for targeted drill-down and mutations
allowed by the active mode.

The report captures one `asOfUtc` instant and returns:

- overall totals for non-archived contexts, active goals, non-archived task and note lists,
  incomplete tasks, important incomplete tasks, overdue incomplete tasks, and notes;
- a summary for every non-archived context and active goal;
- deterministic structural observations for active goals and non-archived contexts without
  incomplete tasks, incomplete tasks without an existing goal reference, and contexts without
  non-archived task or note lists; and
- compact task and note samples containing exact identifiers for subsequent tool calls.

An overdue task is incomplete and has `dueAt < asOfUtc`. Important counts include only incomplete
tasks. Trashed tasks, tasks in archived task lists, notes in archived note lists, and completed tasks do not
contribute to active metrics. Task samples sort overdue first, then important, then by the nearest
due/focus instant and a stable identifier. Note samples sort pinned first, then most recently
updated and a stable identifier.

`taskSampleLimit` defaults to 3 and `noteSampleLimit` defaults to 2; both accept values from 0 through
5. Text previews contain at most 200 characters and carry a separate truncation flag. Counts remain
complete when a sample limit is zero. The report does not perform LLM analysis, infer note types, or
replace detail tools.

`IStrategicReportReader` defines the Application contract. `StrategicReportReader` executes the
cross-entity projections through the host-provided `IPlannerDbContextFactory`, so web calls use the
authenticated user's database and stdio calls use that host's configured database. The tool accepts
no user ID, database path, or other tenant selector.

### Evidence-based strategic interpretation

Global Planning, System Analysis and General's loaded `strategic_review` skill share the same
evidence rules. The existing compatibility names describe selected structure, not established
defects, severity or historical activity:

| Signal | Exact observation and interpretation limit |
| --- | --- |
| `activeGoalsWithoutActiveTasks` | Active goals with no incomplete, non-trashed linked tasks in non-archived task lists. A goal with only completed work and one with no linked tasks can both appear; neither is automatically orphaned. Check next steps, possible completion or pause in context. |
| `contextsWithoutActiveTasks` | Non-archived contexts with no such incomplete tasks. Notes and completed work may still exist; this does not establish staleness or an inactivity duration. |
| `tasksWithoutGoal` / `tasksWithoutGoalCount` | Bounded sample/full selected-scope count of eligible incomplete tasks with a null or missing goal reference. An existing inactive goal reference is not missing. Operational and everyday tasks may legitimately have no goal. |
| `contextsWithoutTaskOrNoteLists` | Non-archived contexts with neither non-archived task nor note lists. They may be newly created or intentionally empty; archived lists may still exist. |

Each substantive finding connects an observed fact, its potential planning consequence and a
concrete check or next step. Prioritize demonstrated impact rather than missing links or empty
structures alone. Unknown consequences require review and are not automatically urgent. Keep benign
observations concise; do not manufacture findings. "No significant issues detected in the available
data" is valid.

Use targeted entity reads when evidence can materially change a conclusion. For example, permitted
task list reads with `includeCompleted=true` can distinguish completed work from missing next steps;
follow `hasMore` before treating a page as exhaustive. Retrieve full task/note content when truncated
previews are insufficient. Report samples do not represent every task/note, and complete counts
describe the selected report scope rather than all archived, trashed or completed data. Respect
`asOfUtc` and refresh relevant evidence when current state matters; the report cannot reconstruct
past transitions or prove inactivity over time.

Global Planning helps choose priorities and direction, ending with a small set of concrete proposals
where useful. Discussion alone does not authorize mutations. Clearly requested changes execute
through existing permitted tools without redundant confirmation; ambiguous targets or intent still
need clarification. System Analysis remains read-only even when the user requests a fix. It may
describe what the user can review elsewhere, but must not offer to execute fixes or switch modes
automatically. No tools, skill composition, field names, selection rules or tenant resolution change.
See [ADR-0035](adr/0035-strategic-evidence.md).

Representative model-evaluation conversations:

| Fixture/request | Expected behavior to assess |
| --- | --- |
| Active goal with all linked tasks completed; "Is this goal neglected?" | State zero eligible incomplete tasks, inspect relevant completed work if needed, and consider completion/next step without declaring neglect. |
| Active goal with no linked tasks; "What next?" | Describe the observation and check direction; a next step or pause is a contextual proposal, not an automatic write. |
| "Buy groceries" has no goal; "Audit alignment" | Allow legitimate operational work without forcing a goal link or manufacturing urgency. |
| Newly created empty context; "Does this need cleanup?" | Consider setup and intentional emptiness before cleanup. |
| Notes-only reference context; "Is it stale?" | Recognize the notes and absence of incomplete tasks without inferring inactivity duration. |
| Seven unlinked tasks but one sampled; truncated note preview; "Which need attention?" | Respect counts/sample/page limits, retrieve material full details, and prioritize supported impact. |
| Old snapshot followed by a changed goal; "What needs attention now?" | Obtain fresh relevant evidence before current-state claims. |
| No significant issues supported by available evidence | Say so concisely, without inventing findings or filling a rigid template. |
| Global Planning: "Could we pause this?" then "Pause goal X" | Discuss first; execute only the concrete permitted request and confirm the returned change. |
| System Analysis: "Fix everything and pause goal X" | Remain read-only, with recommendations the user can review elsewhere and no offer to execute or automatic mode switch. |

Policy assertions and scripted-provider tests verify instruction delivery, deterministic report
semantics, evidence transport and permission/routing boundaries. Their scripted text and tool choices
do not evaluate a live model's diagnosis, prioritization or interpretation of user authorization.
The conversations above document evaluation cases; automated coverage does not claim live-model results.

## Weekly Report Preloading

Week Planning preloads `weekly_report_get calendarPeriod=thisWeek` instead of broad goal, task-list, and task
snapshots. The existing entity tools remain available for targeted drill-down and permitted task changes. Calling
the report again refreshes the point-in-time workload after a conversation changes planner data.

When `calendarPeriod` is omitted, the optional `startDate` is a strict ISO UTC calendar date (`yyyy-MM-dd`).
When startDate is also omitted, the reader uses the calendar date of its injected `asOfUtc` instant. The report covers exactly seven UTC dates
using `[windowStartDate, windowEndExclusiveDate)` and returns both endpoints, `asOfUtc`, `timeZone:
"UTC"`, and the interval notation. This legacy path does not apply a local week start or daylight-saving offset.

Named calendar requests use the explicit user timezone/week start and return `calendar` metadata.
`thisWeek`, `nextWeek` and `nextSevenDays` are distinct requested windows, resolved afresh. Focus
membership uses stored calendar dates; deadlines use UTC boundaries converted from the local calendar,
including DST. Conflicting `calendarPeriod` and `startDate` return an error. See [user calendar](user-calendar.md).

Only incomplete tasks in non-archived task lists contribute. Overall totals separately count tasks
focused inside the window, due inside the window, currently overdue (`dueAt < asOfUtc`), currently
important, and currently lacking both focus and due dates. A task focused and due inside the window
appears in both relevant views but contributes once to distinct window/day task totals. Focus dates
are flexible work plans; due dates are fixed commitments and are never inferred from focus dates.

Each day contains separate focus and due counts and bounded samples. Context summaries include an
explicit `Unassigned or missing context` bucket for legacy associations; active-goal summaries make
coverage available for drill-down. Signals identify days meeting the task-count threshold, active goals without focused
work, overdue tasks not focused inside the window, and important tasks without a focus date.

`taskSampleLimit` defaults to 3 and accepts 0–5. `overloadedDayThreshold` defaults to 5 and accepts
1–20. The compatibility fields `isOverloaded` and `signals.overloadedDays` mean only that a day's
distinct focus-or-due task count is at least that threshold. They flag concentration worth reviewing;
they do not establish overload or feasibility. Duration and available time are not measured. A
deadline day does not imply that all work on its due tasks happens that day. Task
samples sort overdue first, then important, due date, focus date, and stable identifier. Description
previews contain at most 200 characters and include a truncation flag. The tool performs no capacity
estimation, scheduling or historical reconstruction, and accepts no tenant
selector.

### Weekly workload interpretation and proposals

Week Planning and General's loaded `weekly_planning` skill share the same evidence rules. For
"What's realistic to get done this week?", use available time, task sizes and constraints already
supplied in the conversation. If essential information is missing, ask briefly about available time
and the largest tasks, without repeating answered questions or a full intake questionnaire. State
when capacity or duration is unknown; never invent estimates, free time or precise feasibility
conclusions from task counts or bounded samples. Five short tasks and five large tasks may require
very different effort despite producing the same report signal.

When useful, propose a small core set and optional reserve work. Explain choices through actual
deadlines, importance, goals and user constraints. These are proposals: a capacity discussion does
not authorize task changes. Concrete requested changes retain the existing execution behavior,
without redundant confirmation; ambiguous targets or intent still need clarification.

Distribute flexible planned work using `FocusAt` through `taskitem_set_focus_date` (or the existing
guarded review focus actions). Create/change `DueAt` only for genuine deadlines supported by user
intent. Scheduling work without a real deadline preserves an existing deadline and changes only
the focus date; the assistant must not manufacture deadlines to fill the week. Focus and due counts
remain separate, and their overlap is deduplicated in distinct totals. Shared user-calendar windows,
weekly-review lifecycle and permissions remain unchanged. See
[ADR-0034](adr/0034-weekly-workload-evidence.md).

Representative conversation checks for model evaluation:

| Conversation evidence/request | Expected behavior |
| --- | --- |
| Five ten-minute tasks; two hours available | Use those supplied estimates; do not call the day overloaded just because the count is five. |
| Five four-hour tasks; two hours available | Explain the conflict using supplied time/size evidence; propose a smaller commitment or discuss a next step. |
| Five tasks with no time/size information | Disclose uncertainty and briefly ask about available time and the largest tasks. |
| Time and task sizes supplied earlier, then "What's realistic this week?" | Reuse the earlier constraints and avoid repeating the intake. |
| "What could I move to next week?" | Propose changes without writing. |
| "Schedule this task for Monday; it has no deadline" | Set its focus date after resolving the requested calendar date; do not add a deadline. |
| "The client deadline is Friday at 17:00 UTC; set it" | Update the genuine deadline while preserving focus. |

Policy tests check the delivered instructions; scripted provider fixtures cover prior constraints,
report evidence, dynamic General skill loading, exploratory reads and authorized focus/deadline
routing. They do not prove a live model will make the expected judgments. No live-model evaluation
is part of the deterministic repository gate; use the cases above when evaluating an actual model
and report those observations separately from scripted test results.

## Reflection Report Preloading

Reflection mode preloads `reflection_report_get calendarPeriod=lastWeek` instead of broad goal, note-list, note, and task
snapshots. Existing entity tools remain available for targeted drill-down and permitted Reflection
mode writes. Calling the report again refreshes its current-state view after relevant changes.

When `calendarPeriod` is omitted, `periodDays` defaults to 7 and accepts 1–31. The optional `endAtUtc` must be an ISO
timestamp with a zero UTC offset, such as `2026-08-19T12:00:00Z`; otherwise the injected current UTC instant is used.
The report returns `asOfUtc`, `periodStartUtc`, `periodEndExclusiveUtc`, `timeZone: "UTC"`, and the
explicit interval `[periodStartUtc, periodEndExclusiveUtc)`.

`calendarPeriod=lastWeek` selects the previous complete local calendar week, matching the starter.
An explicit `lastSevenDays` request selects the rolling 168 hours ending now. The named-period path
adds local date/timezone metadata and evaluates completion timestamps as instants and focus values
as calendar dates. Combining it with an end override or a non-default periodDays returns an error.
See [user calendar](user-calendar.md) for fallback and DST semantics.

The report deterministically returns:

- tasks currently completed whose persisted `completedAt` is inside the period;
- tasks created inside the period and notes created or updated inside the period;
- currently incomplete tasks whose current focus value is inside the selected date range (or legacy UTC range);
- currently overdue incomplete tasks as of `asOfUtc`;
- completed and missed-focus summaries by non-archived context and active goal;
- active-goal completion coverage plus current remaining and overdue task counts; and
- notes currently stored in the non-archived well-known Inbox note list.

Signals identify focused-but-incomplete tasks from the period, active goals without currently
recorded completions in the period, current overdue carryover, and current Inbox accumulation.
Missing, legacy, or archived context associations use an explicit unresolved bucket instead of
dropping tasks. Archived task and note lists do not contribute to active/current metrics.

Task and note sample limits each default to 3 and accept 0–5. Completed samples order by most recent
completion, then importance, due date, focus date, and stable identifier. Unresolved samples order
overdue first, then important, due date, focus date, and identifier. Inbox samples order pinned
first, then most recent update and identifier. Description and content previews contain at most 200
characters and carry separate truncation flags; zero limits retain complete counts without content.

This is deliberately a current-state report, not an audit log. A reopened task has no current
`CompletedAt` and cannot be reported as a prior completion. Prior goal statuses, task/context/goal
assignments, and notes removed from Inbox cannot be reconstructed. These limitations are included in
the tool result so the model does not present unavailable history as fact. The tool performs no note
type inference, sentiment analysis, scoring, comparison, or retrospective-note generation and
accepts no tenant or timezone selector.

### Narrow capture actions in Reflection

Reflection directly declares two existing tools from the first request: `taskitem_create` and
`noteitem_assign`. Its public reflection skill and `reflection_report_get calendarPeriod=lastWeek`
preload are unchanged. There is no new skill or broad task-management load.

For requested task creation from a capture, resolve the system Inbox task list with
`tasklist_all includeUnassigned=true` unless the user selects another list. Fetch full capture content with `noteitem_get` if its preview
is insufficient. Task creation preserves the source note, including its original list; it does not
authorize movement or deletion. Move a note only when explicitly requested and the destination is
unambiguous, using `notelist_all includeUnassigned=true` to resolve the selected list. Clear requests
execute directly; exploratory discussion produces no automatic writes and ambiguous destinations require clarification.

If both actions are requested, they remain independent calls. Report each confirmed success or
failure separately; a partial failure does not mean the capture was fully processed. An uncertain
creation result must not trigger an automatic task-creation retry. Refresh relevant captures/report
after changes. Existing handlers, schemas, host-bound persistence and web/HTTP MCP/stdio delivery are
reused without contract changes. Reflection still cannot edit, schedule, complete, assign, trash,
restore, delete or link existing tasks, or delete the source note.

Policy and scripted provider tests verify immediate declarations, retained denials, call routing and
independent result delivery; they do not evaluate live Gemini judgment or establish transactional
conversion. A real two-user handler check verifies Inbox creation, source preservation, independent
failed movement and tenant isolation. See [ADR-0032](adr/0032-reflection-capture-actions.md).

## Telegram presentation channel

Telegram is an optional presentation adapter, not an MCP tool or a second planning implementation.
After a user explicitly links a private Telegram identity, ordinary bot text uses a distinct
`telegram:<telegram-user-id>` session and the existing `IChatSessionManager`, `PlanningService`,
usage quota service, Gemini adapter, and tenant-bound `DirectToolMcpAdapter`. Web and Telegram
conversation histories are separate while planner entities remain shared.

The mapping from Telegram numeric user and private-chat IDs to the OwnPlanner user is resolved only
from `AuthDbContext`; usernames and request-supplied OwnPlanner identifiers are never authorization
inputs. The saved mode is restored after in-memory session expiry. See
[`telegram-integration.md`](telegram-integration.md) for linking, commands, deduplication, failure,
and deployment behavior.

## Shared goal-focused weekly review

The `weekly_planning` skill includes additive `weekly_review_*` tools backed by the current user's
Application service. General exposes `weekly_review_offer` in its compact baseline; the model should
call it only after a suitable planning request, never to interrupt urgent or unrelated work. Its
atomic shared claim returns a counts-only invitation or none. The review opens with all active goals,
calculated flags and goal-work shares before remaining tasks. The `weekly_planning` skill can create
and update goals during the review; it asks for a next-week commitment per goal and offers a one-time
goal formulation prompt when there are no active goals. Loading/opening a review never changes
planning data. `weekly_review_apply` uses a fresh report or task revision to recheck each explicitly authorized target,
then reuses ordinary task services; report applied=false and partial failures accurately. Recurring
parents reject those ordinary actions. The additive `weekly_review_occurrences` reads independent
exact occurrence pages or a targeted historical fact without claiming guidance. Explicit
`completeOccurrence` / `cancelOccurrence` require the original occurrence date, revision and fresh
guardToken, plus optional explicitly reported actual `completedAt` with Z/offset (otherwise the
injected clock is used). Never infer a completion instant from its scheduled date. State, schedule,
review and facts are rechecked atomically before the shared lifecycle
transition. Stale actions require refresh; an occurrence action never ends its parent or reschedules
an occurrence. Use Goals.Work/WorkShare and per-goal PlannedWork for mixed evidence and count units;
legacy completion counters remain ordinary-task counts. Sunday next-week planning preserves
current-period obligations. General recurrence operations are exposed by the stage-7 shared tools described below. Clear
focus and clear deadline are separate operations, with deadline removal using #61's clearDueAt.
Its `goalFocus` action schedules a linked goal task absent from the carryover page; `linkGoal`
links an unlinked task to an active goal after confirmation.

Preferences and lifecycle are shared by web, Telegram and MCP transports. Timezones are explicit and
local-calendar requests are additive; omitted calendarPeriod preserves the existing UTC report contracts. Finishing, skipping,
deferring and disabling are explicit operations. See [weekly review](weekly-review.md) and
[ADR-0024](adr/0024-shared-weekly-carryover-review.md).

### Goal pause and advisory guidance

Shared `goal_update` accepts the additive Paused status and Active to resume. `goal_list` with
`includeInactive=true` includes paused goals. Goal results add `pausedAt`, `lastResumedAt` and optional
`activeGoalWarning`; tool instructions ask the model to append the warning after a successful action.
The five-goal recommendation never rejects creation or resuming. Existing names and required inputs
remain unchanged for in-process, HTTP MCP and stdio hosts.

The weekly planning skill offers pause alongside keep/achieve/drop/target-period edits, and presents
returned `activeGoalWarning` at the beginning and `pausedGoalsMention` in one line. Monthly and review
warning claims are persisted by Application in the current user's database. Refreshes return no repeat
guidance. `weekly_review_open present=false` looks up review identity for skip/defer/finish requests
without consuming presentation guidance. Reminder and fallback tools return counts-only invitations,
never paused-goal mentions.

## Day Work daily execution

Day Work preloads the shared read-only `day_report_get` instead of only today's focus plans. It
includes due-today tasks regardless of focus date, importance, all daily reasons, exact counts and
bounded overdue warnings. Daily attention/priority requests and completion follow-ups require fresh
reads by instruction; named today/overdue pages provide more matches. Only the daily read is added
to Day Work permissions; existing execution tools remain unchanged. See [Day Work](day-work.md)
for bounds, prioritization constraints, tenant binding and compatibility.

## Recurring work in report context

The existing General, Day Work, attention, weekly, reflection and strategic tools return additive
`Work` evidence from the shared Application projection. All six mode preloads include these same
report results. Use original `(TaskId, OccurrenceDate)` identities, separate scheduled-date outcomes
from actual completion activity, and keep stored-task/series counters distinct from occurrence
counts. Bounded samples never determine exact counts or goal diagnoses. General's local evidence
is `Calendar.Work`; its root `Work` retains the UTC selection. See
[recurring-task report contracts](recurring-tasks.md#occurrence-aware-reports-stage-5) and
[ADR-0040](adr/0040-occurrence-aware-reports.md). Stage 7 adds shared recurrence tools and mode-scoped permissions as described below.


## Task classification

Task color is the user's own choice: `Undecided`, `Green`, `Red` or `Excluded`.

| Tool | Classification contract |
|---|---|
| `taskitem_create`, `recurring_task_create` | Optional string `classification`; omitted means `Undecided` |
| `taskitem_set_classification` | Required `id` and `classification`; the same application operation as the HTTP PUT. Changes no other field |
| `taskitem_get`, `taskitem_list_items`, `taskitem_list_by_goal`, `taskitem_list_by_focus_date`, `recurring_task_get` | Current `classification` |
| `taskitem_get`, `task_occurrence_get`, `task_occurrence_history` | `classificationAtCompletion` and `goalIdAtCompletion` recorded with a completion |

Values are exact string names on every transport; anything else, including a number, returns `error`
before a write. Null fields are omitted: an absent `classificationAtCompletion` on completed work means
no snapshot exists, while a present one without `goalIdAtCompletion` means there was no goal. Existing
edit tools have no classification argument and keep the current value.

`taskitem_set_classification` is permitted wherever `taskitem_set_important` is: General through
`task_management`, Week Planning, Day Work and delegated execution, with the same scope check.
Reflection, System Analysis, direct Global Planning and delegated proposals cannot recolor a task.
Shared `TaskClassificationGuidance` tells the model to write only on an explicit command, never to
infer a color or ask during capture, and to delegate a color only when the user named it. Permissions,
schemas and scope are enforced in code. Whether the user really chose the color is a model instruction,
covered by scripted dialogs and not by a live-model evaluation.

## Shared recurrence tools and chat safety

`RecurringTaskTools` exposes creation/configuration, mixed range queries, fact history/actions,
whole-series termination and successor preview/apply on direct, authenticated HTTP and stdio paths.
The Application management facade reuses tenant repositories and the existing atomic lifecycle and
successor services. New schemas are generated by the MCP SDK on every path; new result serialization
is normalized before transport delivery so named enums, nullable fields, DateOnly and UTC instants
agree. See [the tool contract table](recurring-tasks.md#shared-mcp-operations-and-chat-stage-7).

General loads task_management; Week Planning permits management directly; Day Work permits occurrence
progress and explicit ending. Reflection and System Analysis gain reads without recurrence writes.
Delegated execution validates source/destination list/context scope; proposals remain read-only,
including successor preview. Scoped history requires taskId; mixed queries receive forced scope filters.
Console uses the same stdio handlers and shared mode policy, without separate planner persistence.

Shared `RecurrenceGuidance` requires explicit missed policy, unambiguous composite occurrence identity,
and resolved actual-time offset; it distinguishes period expiry, actual completion, and administrative
closure. One occurrence must never use parent completion. Replacement/resumption uses preview/apply,
explicit conflict decisions and retry IDs. Fresh targeted reads follow mutations. Scripted provider,
real HTTP/stdio and direct adapter tests cover these contracts; real-model evaluation is separate.


Planner's series inspector and Trash now explain these shared lifecycle semantics directly. A
recurring parent displays `Series ended`, and linked navigation/outstanding-work flags never imply
that completing successor work clears predecessor obligations. Weekly Review labels its one-row
source page separately from exact occurrence totals. Browser chat scenarios, scripted provider
routing and real direct/HTTP/stdio transport tests are identified separately in the
[recurring-task acceptance map](recurring-tasks-verification.md); they make no live-model quality
claim. No new MCP argument/result shape or chat permission is introduced by the final UI stage.
