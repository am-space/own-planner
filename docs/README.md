# OwnPlanner documentation

This index separates current system documentation from proposed work and historical records.
Documentation maintenance rules are in [`AGENTS.md`](AGENTS.md).

## Current system

These reference documents describe how OwnPlanner works now and should be updated with the code they
describe.

| Document | Purpose |
|---|---|
| [`architecture-layers.md`](architecture-layers.md) | Project boundaries and dependency direction |
| [`ai-integration.md`](ai-integration.md) | Gemini chat orchestration and MCP tool execution |
| [`database-schema.md`](database-schema.md) | Central authentication and per-user database model |
| [`email-configuration.md`](email-configuration.md) | Transactional email configuration and deliverability |
| [`docker.md`](docker.md) | Container build and operating notes |
| [`testing.md`](testing.md) | Local, CI, and deterministic browser E2E verification |
| [`dependency-baselines.md`](dependency-baselines.md) | Supported dependency majors, compatibility exclusions, and audit commands |
| [`planner-workspace.md`](planner-workspace.md) | Planner UI, task colors, HTTP contract, and tenant-safe access |
| [`telegram-integration.md`](telegram-integration.md) | Private Telegram bot setup, identity, delivery, and cleanup |
| [`day-work.md`](day-work.md) | Daily execution, deadlines, overdue warnings and bounded drill-down |
| [`general-attention.md`](general-attention.md) | Today-first General attention, exact counts and section drill-down |
| [`user-calendar.md`](user-calendar.md) | Shared local dates, named periods, UTC fallback and compatible report options |
| [`recurring-tasks.md`](recurring-tasks.md) | Recurrence engine, lifecycle, successors, reports/review, MCP/chat and one-row series presentation |
| [`recurring-tasks-verification.md`](recurring-tasks-verification.md) | Parent acceptance evidence, lifecycle-entry audit and deterministic/live-model distinction |
| [`weekly-review.md`](weekly-review.md) | Goal-focused local-calendar reviews, reminders, settings and delivery policy |
| [`chat-presentation.md`](chat-presentation.md) | Scoped Markdown and responsive chat styles |

## Plans

The [OpenSpec pilot](openspec.md) delivered task colors, V1.1. Its current behavior is in the
[task colors specification](../openspec/specs/task-colors/spec.md); the original plan is
[archived](../openspec/changes/archive/2026-12-26-add-task-colors/proposal.md). The
[task lifecycle specification](../openspec/specs/task-lifecycle/spec.md) describes creating, editing,
completing and reopening an ordinary task. Pilot changes use
[`openspec/changes/`](../openspec/changes/) and publish current behavior in
[`openspec/specs/`](../openspec/specs/). The plan lifecycle below covers other work.

Active implementation plans live directly in `docs/` as `*-plan.md`:

No active implementation plans are currently listed.

Potential work without an implementation commitment lives in `backlog/`:

- [OpenSpec retrospective plan](backlog/openspec-retrospective-plan.md) — document existing behavior in small, verifiable sections, starting with ordinary tasks.
- [Task colors, V1.2](backlog/task-colors-plan.md) — suggest classifications during planning and find the next green step.
- [Task color analytics, V1.3](backlog/task-color-analytics-plan.md) — review activity by goal and correct historical classifications.
- [Goal types, V2](backlog/goal-types-plan.md) — tailor planning and reflection to development and maintenance goals.

Knowledge management will be developed in a separate repository; the former OwnPlanner proposals
are preserved under [Historical plans](#historical-plans).

When backlog work becomes active, move its plan into `docs/`. When it ships, record the implemented
decision in an ADR and move the original plan into `archive/`.

## Architecture decision records

ADRs describe decisions as actually shipped. Start new records from [`adr/template.md`](adr/template.md).

- [`ADR-0001`](adr/0001-deferred-planner-dbcontext-factory.md) — deferred per-user `AppDbContext` creation
- [`ADR-0002`](adr/0002-chat-context-management.md) — chat context management
- [`ADR-0003`](adr/0003-email-sending-password-reset.md) — outbound email and password reset
- [`ADR-0004`](adr/0004-task-list-token-reduction.md) — task-list token reduction
- [`ADR-0005`](adr/0005-mcp-wire-non-ascii-escaping.md) — MCP non-ASCII wire escaping
- [`ADR-0006`](adr/0006-gdpr-account-export.md) — GDPR account export
- [`ADR-0007`](adr/0007-gdpr-account-deletion.md) — GDPR account deletion
- [`ADR-0008`](adr/0008-deterministic-browser-e2e-testing.md) — deterministic browser E2E testing
- [`ADR-0009`](adr/0009-read-only-planner-workspace.md) — read-only planner workspace alongside persistent chat
- [`ADR-0010`](adr/0010-deterministic-strategic-reporting.md) — deterministic strategic reporting through focused read models
- [`ADR-0011`](adr/0011-bounded-delegated-task-planning-agent.md) — bounded delegated task planning through authenticated scoped tools
- [`ADR-0012`](adr/0012-private-telegram-presentation-channel.md) — private Telegram presentation channel with explicit account linking
- [`ADR-0013`](adr/0013-deterministic-weekly-workload-reporting.md) — deterministic seven-day UTC workload reporting for Week Planning
- [`ADR-0014`](adr/0014-deterministic-current-state-reflection-reporting.md) — deterministic current-state reflection reporting with explicit historical limits
- [`ADR-0015`](adr/0015-recoverable-task-trash.md) — recoverable task deletion with explicit permanent removal
- [`ADR-0016`](adr/0016-bounded-delegated-task-lifecycle-mutations.md) — bounded delegated task completion and recoverable Trash
- [`ADR-0017`](adr/0017-supported-dependency-baselines.md) — supported runtime and dependency baselines
- [`ADR-0018`](adr/0018-headless-deployment-agent-testing.md) — headless black-box deployment and opt-in live-AI verification

- [`ADR-0019`](adr/0019-scoped-chat-markdown-presentation.md) — scoped chat Markdown presentation
- [`ADR-0020`](adr/0020-request-scoped-chat-skills.md) — request-scoped chat skills alongside directly callable agents
- [`ADR-0021`](adr/0021-general-default-chat.md) — General default chat and bounded initial context
- [`ADR-0022`](adr/0022-chat-capabilities-and-delegation.md) — shared mode capabilities, direct task management and bounded proposals
- [`ADR-0023`](adr/0023-explicit-task-deadline-clearing.md) — explicit deadline clearing with compatible partial updates

- [`ADR-0024`](adr/0024-shared-weekly-carryover-review.md) — shared local-calendar weekly carryover review

- [`ADR-0025`](adr/0025-microsoft-testing-platform.md) — xUnit package 4.x and native Microsoft Testing Platform verification
- [`ADR-0026`](adr/0026-goal-focused-weekly-review.md) — goal-first review, computed flags and guarded commitments
- [`ADR-0027`](adr/0027-paused-goals-and-focus-guidance.md) — paused goals, resume grace and shared advisory guidance
- [`ADR-0028`](adr/0028-task-goal-link-suggestions.md) — semantic task goal suggestions and focused confirmed linking

- [`ADR-0029`](adr/0029-shared-user-calendar.md) — shared user-calendar periods across planning modes

- [`ADR-0030`](adr/0030-general-week-attention.md) — today-first current-week attention in General

- [`ADR-0031`](adr/0031-day-work-deadlines.md) — daily execution with today's deadlines in Day Work

- [`ADR-0032`](adr/0032-reflection-capture-actions.md) — narrow capture actions in Reflection

- [`ADR-0033`](adr/0033-dedicated-weekly-review-page.md) — dedicated Weekly Review route and preference-only Settings

- [`ADR-0034`](adr/0034-weekly-workload-evidence.md) — count-based concentration signals and evidence-based weekly proposals

- [`ADR-0035`](adr/0035-strategic-evidence.md) — evidence-based strategic diagnoses and mode-specific proposals

- [`ADR-0036`](adr/0036-recurrence-calendar-foundations.md) — internal recurrence contracts and bounded calendar calculation

- [`ADR-0037`](adr/0037-recurrence-persistence-lifecycle.md) — per-user recurrence facts and explicit lifecycle reconciliation

- [`ADR-0038`](adr/0038-linked-recurrence-successors.md) — atomic schedule replacement/resumption with conflict previews and retry keys

- [`ADR-0039`](adr/0039-unified-recurrence-reads.md) — exact mixed planning pages and independent occurrence-fact history

- [`ADR-0040`](adr/0040-occurrence-aware-reports.md) — mixed work evidence and separate scheduled/activity report selections

- [`ADR-0041`](adr/0041-occurrence-aware-weekly-review.md) — frozen occurrence-aware review, mixed evidence and atomic guarded actions
- [`ADR-0042`](adr/0042-shared-recurrence-mcp-chat.md) — shared recurrence operations, stable MCP contracts and scoped chat safety

- [`ADR-0043`](adr/0043-recurring-series-planner-readiness.md) — series Planner details, outstanding predecessor work and final integration evidence
- [`ADR-0044`](adr/0044-task-colors-and-completion-snapshots.md) — current task color, completion snapshots and field-level task writes
- [`ADR-0045`](adr/0045-date-only-deadlines-and-card-time-zone.md) — date-only deadlines and the time zone of Planner cards

## Historical plans

Archived plans preserve the original intent but may differ from the final implementation. For
implemented plans, prefer the linked ADR when determining current behavior.

- [`archive/recurring-tasks-plan.md`](archive/recurring-tasks-plan.md) — eight-stage recurring-task implementation; see ADR-0036–0043 and the acceptance evidence map
- [`archive/strategic-evidence-plan.md`](archive/strategic-evidence-plan.md)
- [`archive/weekly-workload-guidance-plan.md`](archive/weekly-workload-guidance-plan.md)
- [`archive/weekly-review-page-plan.md`](archive/weekly-review-page-plan.md)
- [`archive/reflection-capture-actions-plan.md`](archive/reflection-capture-actions-plan.md)
- [`archive/day-work-deadlines-plan.md`](archive/day-work-deadlines-plan.md)
- [`archive/general-week-attention-plan.md`](archive/general-week-attention-plan.md)
- [`archive/shared-user-calendar-plan.md`](archive/shared-user-calendar-plan.md)
- [`archive/weekly-carryover-review-plan.md`](archive/weekly-carryover-review-plan.md)
- [`archive/goal-focused-weekly-review-plan.md`](archive/goal-focused-weekly-review-plan.md)
- [`archive/paused-goals-plan.md`](archive/paused-goals-plan.md)
- [`archive/task-goal-suggestions-plan.md`](archive/task-goal-suggestions-plan.md)
- [`archive/clear-task-deadline-plan.md`](archive/clear-task-deadline-plan.md)
- [`archive/email-sending-plan.md`](archive/email-sending-plan.md)
- [`archive/task-list-token-reduction-plan.md`](archive/task-list-token-reduction-plan.md)
- [`archive/e2e-testing-plan.md`](archive/e2e-testing-plan.md)
- [`archive/read-only-planner-workspace-plan.md`](archive/read-only-planner-workspace-plan.md)
- [`archive/dynamic-chat-skills-plan.md`](archive/dynamic-chat-skills-plan.md)
- [`archive/chat-capabilities-delegation-plan.md`](archive/chat-capabilities-delegation-plan.md)
- [`archive/general-default-chat-plan.md`](archive/general-default-chat-plan.md)

- [`archive/chat-markdown-styles-plan.md`](archive/chat-markdown-styles-plan.md)

The following proposals were withdrawn without implementation in OwnPlanner because knowledge
management moved to a separate repository:

- [`archive/knowledge-core-plan.md`](archive/knowledge-core-plan.md)
- [`archive/knowledge-retrieval-plan.md`](archive/knowledge-retrieval-plan.md)
- [`archive/knowledge-migration-plan.md`](archive/knowledge-migration-plan.md)

## Supporting records

- [`upstream-issue-mcp-wire-encoder.md`](upstream-issue-mcp-wire-encoder.md) — prepared upstream MCP SDK issue and reproduction details
