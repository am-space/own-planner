---
name: openspec-baseline
description: Reconstruct shipped OwnPlanner behavior as reviewable OpenSpec requirements with evidence and traceability. Use for retrospective coverage of an existing workflow, including baseline-* issues. Route proposed behavior changes and bug fixes to their own changes.
---

# OpenSpec baseline for OwnPlanner

Cover one observable workflow per change. Keep the product's behavior intact. Use the
repository's OpenSpec skills for each step, including their approval boundaries.
Read `AGENTS.md`, the applicable component instructions, `openspec/config.yaml`,
[the workflow](../../../docs/openspec.md) and the
[retrospective plan](../../../docs/backlog/openspec-retrospective-plan.md).

Write all project documentation, requirements, scenarios and verification evidence
in English, even when source material is in another language. Use English for
GitHub issues, PRs and review comments.

## Establish what ships

- Read the issue and owner comments. Run `openspec list --json` and
  `openspec list --specs --json`. Check current specs, active work and archives for
  overlap. Follow the repository handoff rules if the owner supplied a plan branch.
  Resume an existing change at its actual review stage. Avoid a second baseline.
- Use `openspec-explore`. Record the current `origin/master` SHA and the matching
  CI run and `api-contracts` artifact. If unavailable, generate the four exports on
  that revision per [testing](../../../docs/testing.md#api-contract-artifacts)
  or record the gap. Separate any changes introduced after the recorded revision.
- Trace each action from the user's entry point through permissions, service and storage
  to the visible result. Compare code, tests, guides and ADRs. Reproduce on isolated
  data. Consider omitted vs cleared inputs, failures, retries, empty results and
  cross-user access. Include background effects and channel differences when relevant.
  Distinguish tool availability from permission to call it, and scripted AI tests from
  observations of live model responses.
- For conflicting evidence or a suspected defect, record reproduction steps, observed
  results, sources and the question for the owner. Ask before resolving material
  ambiguities. Keep confirmed defects and future improvements separate from requirements.
  Never silently fix behavior or enshrine a suspected bug as a guarantee.

## Prepare a proposal for the owner

When asked to capture the baseline, use `openspec-propose` for `baseline-<workflow>`.
Keep the proposal, design, tasks and delta specs in `openspec/changes/<change>/`.
Use the established capability path or add a new capability with a meaningful
`## Purpose` before `## ADDED Requirements`. Give each rule a unique, stable ID.
Reference existing IDs for shared rules. Write observable scenarios with preconditions,
actions and expected outcomes. Include text test cases and identify missing tests.

Start `verification.md` in the change with the revision and evidence for each scenario.
Use one row per scenario and channel where results differ.

| ID | Scenario | Channel | Test or reproducible steps | Result | Open question or decision |
| --- | --- | --- | --- | --- | --- |

Distinguish source inspection, executed checks and unverified claims. Mark unresolved
decisions with `NEEDS CLARIFICATION`. Validate with `openspec validate --all --strict`.
Present the artifacts, discrepancies and questions for review. If the issue requests
a draft PR, share the planning artifacts there and keep that PR for the next stage.

**Stop after the proposal.** Leave code, tests and current specs untouched. Wait for
explicit owner approval of the scenarios and a request to apply. An assignment, a
green CI run or approval of the roadmap alone does not approve the scenarios.

## After approval

1. Confirm the reviewed revision, resolve all clarification markers and recheck any
   drift from `origin/master`. Return changed scenarios to the owner for review.
2. Use `openspec-apply-change` for evidence, documentation and
   [requirement links](../../../docs/openspec.md#requirement-traceability).
   Add missing tests for approved existing behavior. Tag only applicable HTTP and
   MCP descriptions, reachable frontend declarations and tests. Preserve schemas,
   permissions and model-facing instructions. Record inapplicable channels and gaps.
3. Run focused tests, update tasks and evidence, then use `openspec-verify-change`.
   Resolve missing evidence or report blockers before archiving. Run
   `openspec validate --all --strict` before and after sync and archive via
   `openspec-archive-change` in the same PR. Check the resulting current spec,
   archived evidence, guide links and documentation index.
4. Run `./scripts/setup.sh` and `./scripts/verify.sh --all`. Compare `openapi.json`,
   `mcp-tools.json`, `frontend-map.json` and `traceability.json` to the baseline.
   Explain any changes beyond expected ID links. Inspect `unassigned` and
   `unresolved` for the slice after sync, since the matrix indexes current specs only.
   Report scenario coverage, exclusions, checks and outstanding questions in the PR.
   Leave merge decisions to the owner.
