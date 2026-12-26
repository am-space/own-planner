# Planner workspace

OwnPlanner's authenticated web application keeps chat as its central interaction surface while also
providing deterministic browsing for tasks, goals, and notes plus a recoverable task Trash.

## Application layout

The protected React routes share one `PlannerShell`:

- a responsive left navigation area links Chat, Tasks, Weekly Review, Trash, Goals, Notes, and Settings;
- Chat uses the full central workspace;
- Tasks, Weekly Review, Goals, and Notes use the upper workspace with the same mounted chat session in a horizontal
  assistant panel below;
- the assistant can be collapsed for more vertical planner space;
- selecting an item opens complete read-only details in a full-height right-side inspector, making
  navigation, planner/chat, and inspector three sibling desktop columns;
- narrow screens show planner data and chat as mutually exclusive surfaces and use drawers for
  navigation and item details.

The navigation collapse control sits in the navigation header: the expanded panel shows a collapse
chevron beside the product name, while the icon rail shows a centered expand chevron. Task and note
rows use `Context · List` as consistent secondary metadata; recurring task rows also include their
rule summary. Right-side adornments show state. Goal rows use `Horizon · Target` because goals have no context or list relationship.

`ChatPage` remains mounted while protected routes change. Its visible messages, draft, planning mode,
quota, context, loading, and error state therefore survive navigation during the current browser
session. Planner section, filters, search, offset, and selected item are represented by the route and
query string. The assistant's collapsed state is a local `sessionStorage` preference.

The Trash route lists recoverable tasks with restore and permanent-delete actions. Permanent deletion
uses an explicit confirmation dialog and cannot be undone.

The [Weekly Review page](weekly-review.md) at `/planner/review` presents the existing shared goal and
unfinished-task review with pagination and explicit finish, skip and defer controls. It scrolls
within the planner surface and links to its preferences, which are the first Settings section.
Settings contains configuration and a navigation link rather than an inline review. A timezone is
required for manual review; reminders and a Telegram connection are optional.

## HTTP planner API

The additive API surface is authenticated with the existing cookie scheme:

```text
GET /api/planner/tasks
GET /api/planner/tasks/{id}
PUT /api/planner/tasks/{id}/classification
GET /api/planner/tasks/trash
POST /api/planner/tasks/trash/{id}/restore
DELETE /api/planner/tasks/trash/{id}
GET /api/planner/goals
GET /api/planner/goals/{id}
GET /api/planner/notes
GET /api/planner/notes/{id}
GET /api/planner/filter-options
```

Collections return `items`, `totalCount`, `offset`, `limit`, and `hasMore`. The default page size is
25 and the maximum is 100. Task descriptions, goal descriptions, and note content are bounded to
240-character previews in collection responses; complete content is available only from the matching
detail endpoint.

Task filters include search, status, important-only, task list, context, and linked goal. Goal filters
include search, status (Active, Paused, Achieved, Dropped or All), and horizon. Note filters include search, pinned-only, note list, context, and
linked goal. Filtering, deterministic ordering, counting, projection, and paging execute in SQLite
before results are materialized.

The normal response statuses are:

- `200` for a valid collection, detail, or filter-options response;
- `400` for invalid enum, identifier, offset, or limit values;
- `401` when the request is unauthenticated;
- `404` when an item is absent from the authenticated user's database.
- `409` when restore cannot resolve the original task list or permanent deletion targets a task that
  is not in Trash.

## Architecture and tenant isolation

Application owns `IPlannerReadService`, query records, paging validation, response DTOs, and the
`IPlannerReadStore` persistence boundary. Infrastructure implements the boundary with
`PlannerReadStore` and obtains `AppDbContext` exclusively through `IPlannerDbContextFactory`.

`PlannerController` initializes the authenticated user's database through
`IPerUserAppInitializationService` before reading it. The database identity is derived from the
authenticated planner session; planner routes and query parameters never accept a user ID or database
path. The React application calls these HTTP endpoints directly and does not invoke MCP tools for UI
browsing.

`GET /api/planner/tasks` accepts an optional `classification` filter (`Undecided`, `Green`, `Red` or
`Excluded`; absent means all), applied before counting and paging. Task rows and details return the
current `classification`; details add `classificationAtCompletion` and `goalIdAtCompletion`, null when
no snapshot exists. `PUT /api/planner/tasks/{id}/classification` takes `{ "classification": "Green" }`
and returns the task `id` with the saved value. It is idempotent and changes no other field. An
omitted or unknown value, including a number or different letter case, returns 400. A missing, trashed
or another user's task returns 404. A task in an archived list can be classified; the list stays
archived. The Tasks page does not use the filter or this write yet.

The Tasks page remains read-only. Trash and classification mutations delegate to the shared `ITaskItemService`, while
tenant selection and initialization remain controller concerns. No route accepts user or database
identity from the client.

## Verification ownership

- Application tests cover validation and normalized query delegation.
- Infrastructure SQLite tests cover filters, paging, preview bounds, relationships, details, and
  inactive/archived filter metadata.
- Web Server tests cover controller mapping, initialization order, and not-found behavior.
- Playwright E2E tests cover desktop and mobile layouts, chat preservation, deep links, paging,
  details, authentication, malformed input, and two-user isolation across every read surface.


## Recurring series

Task summary/detail responses add optional `recurrence` metadata, null for ordinary tasks:
`summary`, `startDate`, nullable inclusive `endDate`, named `missedPolicy`, nullable
`predecessorTaskId`/`successorTaskId`, `hasOutstandingWork` and
`previousSeriesHasOutstandingWork`. Collection totals/paging remain stored-task units; a series is
never expanded into occurrence rows. Archived-list browsing retains its existing behavior, but
archived/trashed/closed sources contribute no actionable outstanding work.

The read-only inspector displays rule, calendar bounds and missed policy, distinguishes `Series
ended` from completed ordinary work, and explains occurrence completion versus ending/resuming.
Calendar dates display exactly as returned, without converting them to instants. Previous/successor
buttons retain filters and offset while changing URL `selected`; a linked item need not match the
current collection filters. Unavailable links use the existing detail error. The predecessor
indicator concerns the immediate predecessor's complete shortened generation bounds and all
terminal facts, with effective skip-period expiry. Follow links for older ancestors. It does not
estimate workload or imply that successor work satisfies old obligations.

Infrastructure enriches only the selected series and their immediate predecessors in the same
deferred SQLite read transaction as SQL source filtering/count/paging. Both collection/detail
methods enlist that transaction with EF Core. This avoids reserving the tenant database writer; WAL
permits concurrent commits while the response retains its original snapshot. In rollback journal
mode an active shared reader can still delay writer commits. Journal settings and write transaction
semantics are unchanged. No related descriptions are loaded. The
Application projection uses the shared calculator/calendar; reads do not reconcile or write facts.
See [recurring-task reference](recurring-tasks.md) and
[ADR-0043](adr/0043-recurring-series-planner-readiness.md).
