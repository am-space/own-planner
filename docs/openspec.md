# OpenSpec pilot

The first pilot covers task colors. Use this workflow for that slice and for other changes
explicitly selected for OpenSpec. Existing plans continue under [docs/AGENTS.md](AGENTS.md).
There is no need to convert earlier releases.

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
| Explore behavior and ambiguities | `$openspec-explore` | `/openspec-explore` |
| Propose a change | `$openspec-propose` | `/openspec-propose` |
| Implement the reviewed tasks | `$openspec-apply-change` | `/openspec-apply-change` |
| Compare implementation to requirements | `$openspec-verify-change` | `/openspec-verify-change` |
| Sync and archive | `$openspec-archive-change` | `/openspec-archive-change` |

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
