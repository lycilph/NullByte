---
name: implement
description: Implement an approved NullByte specification or task using the repository's development workflow. Use when the user explicitly asks to implement agreed work or invokes @implement. Requires an agreed scope and approach.
---

# Implement

Carry out the approved work as a focused, verifiable change. `AGENTS.md` and the living docs it identifies are authoritative; this skill defines the execution sequence, not a second set of project architecture rules.

Briefly explain what you are doing as you work so the user can follow the implementation.

## 1. Confirm the work

- Identify the approved specification or task and its acceptance criteria.
- If scope, expected behavior, or a material design decision is not agreed, stop and clarify before editing.
- Read `AGENTS.md`, the relevant living docs, affected code, and existing tests.
- Check the current branch and working tree. Treat unrelated or uncommitted changes as the user's work; do not overwrite, discard, or mix them into this task.

## 2. Establish the branch

- Never work directly on `master`.
- Use a focused `feature/<slug>` or `fix/<slug>` branch. Reuse an existing phase branch when the user has asked to keep related work together.
- If the branch state is unclear, the target branch is unavailable, or unrelated changes would be at risk, ask before proceeding.
- Do not push, open a PR, or merge without explicit user approval.

## 3. Implement in slices

- Follow the approved scope and architecture; make the smallest coherent change.
- Use `tdd` for code changes where tests can express the behavior.
- Keep state ownership, project dependency direction, threading, and immutable-boundary invariants intact.
- Avoid speculative abstractions, unrelated cleanup, compatibility shims, and changes to generated files.
- Update tests alongside behavior. Use existing test conventions and shared infrastructure.
- Update the owning living documentation when behavior or developer-facing contracts change. Do not manually edit generated wiki output.
- Revisit acceptance criteria as work progresses; report any required scope change and get agreement before expanding.

## 4. Verify

- Run the focused tests for the owning project first.
- Run relevant build, test, and formatting checks. The repository commands are listed in `AGENTS.md` and `Docs/DEVELOPMENT.md`.
- Check the diff for accidental changes, missing docs/tests, and violations of the approved scope.
- Report only commands actually run and results actually observed. Do not describe CI as passing unless the CI result was checked.

## 5. Finish and hand back

- Summarize the implementation, tests, docs, branch, and any remaining limitations.
- Commit scoped changes on the feature branch when the user has asked for implementation through this skill. This does not authorize pushing, opening a PR, or merging.
- Do not merge to `master`; that always requires explicit approval.
- Ask before moving to a PR or the next independently scoped phase.