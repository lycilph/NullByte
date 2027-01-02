---
name: code-simplifier
description: Simplify and refine recently modified NullByte code for clarity, consistency, and maintainability while preserving behavior. Use when the user explicitly invokes @code-simplifier or asks for a simplification pass over current changes.
---

# Code Simplifier

Refine code so it is clearer, more consistent, and easier to maintain without changing what it does. `AGENTS.md` and the living docs it identifies are authoritative; this skill defines the simplification process, not a second set of project architecture rules.

Briefly explain what you are doing as you work so the user can follow the simplifications.

## 1. Gather context

- Read `AGENTS.md` and the living docs relevant to the changed area (`Docs/ARCHITECTURE.md`, `Docs/GAMEPLAY.md`, `Docs/WPF.md`, `Docs/DEVELOPMENT.md`).
- Check the branch and working tree. Treat unrelated or uncommitted changes as the user's work; refine only what is in scope.
- Focus on code recently modified or touched in the current session unless the user explicitly asks for a broader scope. Confirm the scope when it is unclear.
- Read the surrounding code, callers, tests, and existing conventions before deciding something is redundant.

## 2. Preserve behavior

- Do not change observable behavior: outputs, events, validation order, rejection codes, error messages, threading, ownership, timing, or public contracts.
- Keep `AGENTS.md` hard invariants intact: loop-owned mutation through typed commands/queries, synchronous no-I/O handlers, validate-before-mutate with `CommandResult.Rejected`, no rollback after partial mutation, immutable snapshots and query results, Rx delivery, and project dependency direction. Simplification is not permission to move ownership or bypass boundaries.
- Do not add speculative abstractions, compatibility shims, removed legacy architecture, unrelated cleanup, or changes to generated/build output.
- When a behavior-preserving change is not obvious, leave the code alone rather than taking a risk.

## 3. Apply project standards

- Follow `Docs/DEVELOPMENT.md` and the existing code in the owning project: C# / .NET 11 conventions, nullable reference types, implicit usings, small explicit types, one class per file (except closely related records/enums), and C# naming conventions.
- Respect the Core concern vocabulary and naming rules in `Docs/ARCHITECTURE.md` (`Definition`, `State`, `Formula`, `Message`, `View`, `QueryResult`, `Handler`, `Simulation`, `Projection`, `Snapshot`, `Loop`). Do not merge or split concerns in a way that violates the one-concern-per-file rule.
- Follow `Docs/WPF.md` rules for `NullByte.Presentation`: views own layout, view models adapt views/queries and submit commands, inject `IUiDispatcher`, and keep code-behind limited to view behavior.
- Keep test conventions from `Docs/DEVELOPMENT.md` and `tdd`: `MethodName_StateUnderTest_ExpectedBehavior`, shared setup in `Infrastructure/`, deterministic fake time instead of sleeps.
- Match the style of nearby code before introducing a new pattern. Prefer consistency over personal preference.

## 4. Improve clarity

Look for refinements such as:

- Reducing unnecessary nesting and convoluted control flow.
- Removing redundant code, dead branches, unused members, and abstractions that do not earn their place.
- Improving names and extracting small private helpers where they make intent clearer and stay within the owning concern.
- Consolidating duplicated logic when the shared piece is cohesive and does not cross an ownership or validation boundary.
- Removing comments that merely restate obvious code; keep comments that explain non-obvious intent, invariants, or workarounds.
- Choosing explicit, readable code over clever or overly compact solutions (for example, dense LINQ chains or one-liners that hide validation or mutation order).

## 5. Maintain balance

Avoid over-simplification that would:

- Reduce clarity or maintainability, or make debugging harder.
- Combine unrelated concerns into one method, type, or file.
- Remove helpful abstractions that express a boundary or contract.
- Reorder validation and mutation, hide rejection paths, or blur handler responsibilities.
- Change public contracts, event payloads, or snapshot/save shapes as part of a "cleanup".

## 6. Verify

- Run the focused test project for the owning project first, then broader build, test, and formatting checks from `Docs/DEVELOPMENT.md` when practical.
- Report only commands actually run and results actually observed.
- Update the owning living doc when a refactor changes developer-facing contracts or behavior; do not add history or stale specs.
- Never launch the UI (`dotnet run --project NullByte.Presentation` or a built UI executable) without explicit user approval.
- Do not commit, push, open a pull request, or merge unless the user asked for that or the invoking workflow grants it.
- Summarize the simplifications made, what behavior was preserved, and any remaining risks or follow-up.
