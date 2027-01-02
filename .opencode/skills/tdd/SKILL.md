---
name: tdd
description: Apply a focused red-green-refactor test-driven development loop when changing NullByte code. Use automatically as a supporting discipline during implementation, or when the user explicitly invokes @tdd.
---

# TDD

Use tests to define behavior before implementing it. Keep the loop small and aligned with the approved acceptance criteria.

Briefly explain what you are doing as you work so the user can follow the red-green-refactor loop.

## Red

- Identify the behavior and the owning project/layer.
- Add or adjust the smallest test that expresses one meaningful requirement or edge case.
- Follow the repository's test naming convention: `MethodName_StateUnderTest_ExpectedBehavior`.
- Put shared setup, fakes, and builders in the test project's `Infrastructure/` folder; keep one-off setup local.
- Prefer deterministic tests and fake time; avoid wall-clock sleeps.
- Run the focused test and confirm it fails for the expected reason. If it fails for setup or compilation reasons, correct the test before proceeding.

## Green

- Implement the minimum production change that makes the test pass.
- Preserve NullByte's architecture and hard invariants in `AGENTS.md`; tests must not encourage bypassing ownership, command, threading, or dependency boundaries.
- Run the focused test again and confirm it passes.

## Refactor

- Improve names and structure without changing behavior.
- Keep abstractions proportionate; do not refactor unrelated code.
- Re-run affected tests after refactoring.

## Practical judgment

- Add tests at the layer that owns the behavior. Avoid testing private implementation details when a public contract is available.
- For bug fixes, reproduce the bug with a failing test before fixing it when practical.
- For UI or integration behavior that cannot be covered by a unit test, use the narrowest reliable automated or manual verification available and state the limitation.
- Do not fabricate test output or claim a red/green result unless the commands were run.
- TDD is a development discipline, not permission to change scope, skip approval, commit, push, or merge.