---
name: code-review
description: Perform a read-only, critical review of NullByte changes against the approved requirements, architecture, tests, and repository conventions. Use after implementation or when the user explicitly invokes @code-review.
---

# Code Review

Review changes as an independent quality gate. Find defects and risks; do not rewrite the implementation while reviewing.

Briefly explain what you are doing as you work so the user can follow the review.

## Gather context

1. Read `AGENTS.md` and the living docs relevant to the changed area.
2. Identify the target PR or compare the current branch with its intended base. If the target/base is unclear, ask rather than guessing.
3. Read the approved spec or task and its acceptance criteria.
4. Inspect the complete diff, affected callers, tests, and CI status when available. Distinguish verified facts from unavailable evidence.

## Review priorities

Look for:

- Functional defects, regressions, incorrect edge-case handling, and mismatches with acceptance criteria.
- Violations of game-owner-loop state ownership, typed command flow, synchronous handler rules, immutable snapshots, or Rx delivery boundaries.
- Project dependency direction violations or misplaced responsibilities.
- Threading, async, cancellation, lifetime, disposal, and race-condition risks.
- Missing or misleading tests, nondeterminism, and untested failure paths.
- Documentation drift, accidental generated-file changes, unnecessary abstractions, and unrelated scope.

Do not report stylistic preferences as defects unless they conflict with an established project convention or materially reduce maintainability.

## Findings

- Lead with actionable findings, ordered by severity: **Critical**, **High**, **Medium**, **Low**.
- Every finding must identify the file and line (or the narrowest available location), explain the concrete failure/risk, and state when it occurs.
- Avoid speculative findings. If impact depends on an assumption, state it.
- If no findings are identified, say so and list important verification gaps, such as CI not yet run.
- End with a concise verdict and any recommended follow-up.

## Read-only boundary

- Do not edit files, create commits, push, create or update PRs, post review comments, approve, request changes, or merge unless the user separately asks for that action.
- Do not silently fix findings. Report them for the implementation owner to address.