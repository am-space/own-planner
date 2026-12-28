# Design

## Context

The [proposal](proposal.md) documents behavior that already ships. HTTP MCP, stdio and in-process chat all call the same task tools and the same application service. The Tasks page reads tasks through the planner HTTP API and can change only the color. Each user has a separate planning database, chosen from the authenticated identity.

## Goals / Non-Goals

**Goals:**

- Link each approved scenario to a test that would fail if the behavior changed.
- Keep the diff to tests, ID tokens and documentation links.

**Non-Goals:**

- Fixing the [discrepancies](verification.md#discrepancies-for-the-owner). Each fix the owner wants gets its own issue or change.
- Unifying error texts across channels.

## Decisions

### 1. Specify results, not error texts

A blank title is rejected on every channel, but only the in-process adapter says why (D4). The requirements state that the request fails and nothing is saved. Fixing the message later will not contradict them. For missing tasks and lists the spec requires equal responses, because a difference would reveal that a record exists. The only allowed difference is the ID repeated from the request. Tests check that each repeated ID is the requested one, replace only that ID, and compare the rest.

### 2. Leave questionable behavior out

D1–D3 are absent from the requirements, and the owner chose to handle each one separately. TASK-LIFE-02 therefore covers active lists only. Specifying them would make a possible bug a guarantee. Specifying the opposite would describe behavior that does not ship.

### 3. Reference the color rules

Color preservation and completion snapshots stay in `task-colors`. The scenarios here cite `TASK-COLOR-03` and `TASK-COLOR-09`, and tests that prove both cite both IDs.

### 4. Where IDs go after approval

| Location | IDs |
|---|---|
| `taskitem_create` | TASK-LIFE-02, TASK-LIFE-03 |
| `taskitem_get` | TASK-LIFE-09 |
| `taskitem_update` | TASK-LIFE-04, TASK-LIFE-05, TASK-LIFE-06 |
| `taskitem_set_important` | TASK-LIFE-04 |
| `taskitem_set_focus_date` | TASK-LIFE-07 |
| `taskitem_complete` | TASK-LIFE-01, TASK-LIFE-08 |
| `taskitem_reopen` | TASK-LIFE-08 |
| `GET /api/planner/tasks/{id}` | TASK-LIFE-09 |
| `TaskBrowser` in the Tasks page | TASK-LIFE-02 |

The HTTP operation had no description, so it gets a short one to carry its token. Tokens go at the end of each description, after the usage instructions, as in [requirement traceability](../../../../docs/openspec.md#requirement-traceability). TASK-LIFE-09 applies to every task tool, but only the two read operations carry its token. Tests cover the others. This keeps the text sent to the model short.

### 5. Test at the lowest level that proves the scenario

Field rules go in Domain and Application tests, saved results in Infrastructure tests with SQLite, and channel agreement and isolation in the existing MCP transport tests. One browser test covers the row and the card in both the Open and Completed states. No new test project or helper layer is needed.

## Risks / Trade-offs

- [ID tokens change descriptions the model reads] → Append tokens only and compare all four exports with the baseline.
- [`master` moves before approval, for example with [#115](https://github.com/am-space/own-planner/issues/115)] → Recheck the drift before applying and return any changed scenario to the owner.
- [The probe behind the initial evidence is not in the repository] → The spec gives the inputs, and the tasks turn the uncovered cases into tests.
