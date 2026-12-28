# OpenSpec pilot

The first pilot covers task colors. Use this workflow for that slice and for other changes
explicitly selected for OpenSpec. Existing plans continue under [docs/AGENTS.md](AGENTS.md).
The [retrospective plan](backlog/openspec-retrospective-plan.md) proposes documenting existing
behavior one capability at a time. It covers the current product without reconstructing the
change history of earlier releases.

## Run locally

Use Node.js 24 from [the repository version file](../.node-version). From the repository root run

```sh
npm install -g @fission-ai/openspec@2.4.2
OPENSPEC_TELEMETRY=0 openspec config set telemetry.enabled false
openspec --version
openspec list --json
openspec validate --all --strict
```

The telemetry setting applies to this user's OpenSpec installation. The checkout already
includes the project skills for Codex and Claude Code. Open a new session if your client
has cached an older skill list. Git must preserve the relative symlinks in `.claude/skills/`.

| Step | Codex skill | Claude Code |
|---|---|---|
| Document an existing workflow | `$openspec-baseline` | `/openspec-baseline` |
| Explore behavior and ambiguities | `$openspec-explore` | `/openspec-explore` |
| Propose a change | `$openspec-propose` | `/openspec-propose` |
| Implement the reviewed tasks | `$openspec-apply-change` | `/openspec-apply-change` |
| Compare implementation to requirements | `$openspec-verify-change` | `/openspec-verify-change` |
| Sync and archive | `$openspec-archive-change` | `/openspec-archive-change` |

## Document existing behavior

Use the [OwnPlanner baseline skill](../.agents/skills/openspec-baseline/SKILL.md) for
one workflow from the retrospective plan. For example, ask it to explore ordinary
tasks and prepare `baseline-task-lifecycle` for review. The first handoff includes
scenarios, evidence and open questions. Keep suspected defects separate.

For a new baseline, start from `origin/master` on a dedicated branch. Reserve the
`Plan branch` line for handing off an existing change. After reviewing the scenarios,
explicitly ask the agent to apply the approved baseline in the same PR. This adds
traceability and verification while preserving the behavior of the application.
The baseline skill is maintained in this repository separately from the generated
OpenSpec workflows.

## Follow one change

1. Start from the issue or direct request. Check the relevant [current specs](../openspec/specs/),
   guides and code. Use the issue for motivation, discussion and links.
2. In [changes](../openspec/changes/), create one directory per change. Keep scope in
   `proposal.md`, acceptance scenarios in `specs/<capability>/spec.md`, technical choices in
   `design.md` and work items in `tasks.md`. These replace the active plan for this scope.
3. For a new capability, describe its purpose under `## Purpose` before `## ADDED Requirements`.
   Otherwise archive can generate a placeholder that fails strict validation.
   Give each requirement a stable ID such as `TASK-COLOR-03`. Write observable scenarios
   and derive text test cases before implementation. Review them with the author. Resolve
   every `NEEDS CLARIFICATION` in the change before applying it.
4. Update requirements first if the behavior changes. Cite IDs in tests. Run focused tests,
   `./scripts/verify.sh --all` and the verification skill. Check each scenario against evidence.
5. In the implementation PR, run strict validation, sync the approved changes into
   `openspec/specs/` and archive the change under `openspec/changes/archive/`. Review the
   resulting specs and rerun strict validation. Link guides to the current spec and write
   an ADR for any durable architectural decision. The merged specs describe shipped behavior.

CI runs `openspec validate --all --strict`. It checks structure. An empty project passes.
Requirement IDs, clarification markers and behavior still need review and tests.

## Requirement traceability

When adding or changing behavior covered by OpenSpec, use the stable ID from the approved
change or current spec. Cite only the requirements the operation or component implements.
Leave unrelated legacy behavior untagged. Preserve the IDs when moving code.

| Location | Convention |
|---|---|
| HTTP action | Append one bracketed token per ID to `[EndpointDescription("… [TASK-COLOR-03] [TASK-COLOR-08]")]`. |
| MCP tool | Append the same tokens to the method's `[Description]`. Keep usage instructions first, since the model sees the description. |
| React and TypeScript | Use one `@requirement TASK-COLOR-07` JSDoc tag per ID on the closest component, handler or declaration. Use `@screen /planner/tasks` on a screen entry point when multiple routes share a page. |
| Tests | Use a `// TASK-COLOR-03` comment beside the test or a method name such as `TASK_COLOR_03_SavesOnlyColor`. Verify the observable behavior. |

For example, find `TASK-COLOR-03` in the [task color spec](../openspec/specs/task-colors/spec.md),
the `selectColor` handler, the classification PUT operation, `taskitem_set_classification`
and their tests. Check the `description` fields in the [HTTP and MCP exports](testing.md#api-contract-artifacts)
for the relevant tokens. Plain C# comments alone do not reach those fields.

The frontend map follows static JSX components from literal routes in `App.tsx`. For a page
shared by multiple routes, tag each relevant section's entry function with `@screen`.
Place `@requirement` on a named function, method or individual variable declaration.
Unreachable annotations appear in `unassigned` and have a null route in the matrix.
Runtime navigation and arbitrary function calls are outside this static analysis.

The matrix indexes `openspec/specs/*/spec.md` and skips archived and proposed changes.
Use IDs in the form `TASK-COLOR-03` (uppercase prefix and numeric suffix). Duplicate IDs
are ambiguous and stop generation. References without a current spec appear in
`unresolved`. Test links come from line comments in `OwnPlanner.*.Tests` C# files
and matching IDs in public test method names. Each link points to a source line.

## Hand a change to an implementation agent

The agent may run on another machine and sees only what is on GitHub. The plan does not need
its own PR.

1. Prepare and review the change on `feature/<change-name>` and push the branch.
2. Once you approve the scenarios, create the issue. Link the change, list the PR split if
   there is more than one PR, and add this line with the actual branch name.

   ```text
   Plan branch: feature/<change-name>
   ```

Before implementing an issue that has a `Plan branch` line, the agent fetches `origin` and checks
where the change is. The first matching rule applies.

1. **The change is archived in `origin/master`.** It has already shipped. Ask in the issue and stop.
2. **The change is active in `origin/master`.** Start a new branch from `origin/master` and read
   the change there.
3. **The change is only on the plan branch.** Merge `origin/master` into that branch, continue in it
   and open the PR from it. The plan and the first part of the code land together.
4. **The change is in neither place.** Ask in the issue and stop. Do not reconstruct the plan.

Start each following part from `origin/master` after the previous PR is merged. Follow the
`Plan branch` line only when the repository owner wrote it in the issue body or a comment.

### Scenario approval

A `Plan branch` line written by the repository owner approves the scenarios of the linked change
as they stood when the line was written. The agent starts implementing without asking for
approval again. It asks the owner only about what is still open:

- A `NEEDS CLARIFICATION` marker remains in the change.
- The scenarios changed after the line was written, or have to change because of drift from
  `origin/master` or a finding during implementation. Ask about the changed scenarios only.
  Changes the owner made or already approved need no second review.

This does not apply to `baseline-*` changes. They need the explicit approval described in the
[baseline skill](../.agents/skills/openspec-baseline/SKILL.md).

## Refresh generated skills

Only maintainers regenerating the skills need to set the user-wide profile. In
`openspec config profile` select the six core workflows (propose, explore, apply, update,
sync, archive) plus verify. Preview with `openspec update --dry-run` and review the diff
after `openspec update`. An unmodified core profile can remove verify during regeneration.
The original initialization command was `openspec init --scope project --tools claude,codex`.

Keep the pinned version here and in [CI](../.github/workflows/ci.yml) aligned. Keep project
rules in [config.yaml](../openspec/config.yaml). The generated OpenSpec skills are distributed
under the [upstream MIT license](../openspec/LICENSE). See the upstream
[customization guide](https://github.com/Fission-AI/OpenSpec/blob/main/docs/customization.md).
