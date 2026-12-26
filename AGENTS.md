# NullByte Agent Guide

Compact operating rules for AI coding agents. Load only the docs relevant to the task.

## Project truth

- `feature/simplified-rewrite` is a greenfield rewrite of an incremental hacking game in C# / WPF on .NET 11.
- Living documentation in `Docs/` describes implemented behavior; specs in `Specs/` are historical design records, not active plans.
- Removed legacy code and docs live in git history. Do not restore or copy old architecture.
- Production projects are exactly `NullByte.Core`, `NullByte.ScriptApi`, `NullByte.Scripting` and `NullByte.Presentation`.

## Hard invariants

- Only code running on the game-owner loop mutates game state; all state-changing inputs are typed `ICommand<TResult>` through `IGame.SendAsync`.
- Handlers and fixed-step advancement are synchronous, do no I/O, never block, never call back into `IGame`, and never expose mutable state.
- Validate expected rejection cases before mutating; ordinary rejection returns `CommandResult.Rejected`. There is no rollback after partial mutation.
- Reads return immutable snapshots (`Current`/`Views`) or immutable query results (`QueryAsync`).
- Views and events are delivered off the loop through Rx without custom broadcast/observer machinery.
- Event rules and narrative/dialogue conditions run on the game-owner loop immediately after each command or simulation step; rule triggers match only event payloads, while state-dependent checks run in loop command/query handlers or read-only condition evaluation.
- `Core` references only `System.Reactive` (and optional logging abstractions): no WPF, I/O or Roslyn. `ScriptApi` references nothing. `Scripting` references `Core` and `ScriptApi`. `Presentation` references `Core` and `Scripting`.
- Do not add compatibility shims for old saves, content or APIs unless requested.

## Read by task

| Task | Read |
|---|---|
| Contracts, loop, threading, commands/views/events | `Docs/ARCHITECTURE.md` |
| Progression, narrative, content, rules | `Docs/GAMEPLAY.md` |
| Build, tests, conventions, workflow | `Docs/DEVELOPMENT.md` |
| Gameplay/story/content writing | `Docs/DESIGN.md` |
| WPF views and view models | `Docs/WPF.md` |

## OpenCode skills

Use the focused skill for the current activity; skills supplement this guide and must not override its invariants or approval boundaries.

| Activity | Skill |
|---|---|
| Challenge assumptions and clarify an idea | `.opencode/skills/grill-me/SKILL.md` |
| Turn agreed requirements into a specification | `.opencode/skills/to-spec/SKILL.md` |
| Break an approved specification into tasks | `.opencode/skills/to-tickets/SKILL.md` |
| Implement approved work on a feature branch | `.opencode/skills/implement/SKILL.md` |
| Apply red-green-refactor during code changes | `.opencode/skills/tdd/SKILL.md` |
| Independently review a diff or pull request | `.opencode/skills/code-review/SKILL.md` |
| Scan the codebase for architecture deepening opportunities | `.opencode/skills/improve-codebase-architecture/SKILL.md` |

Use `grill-me` and `to-spec` before substantial new work when requirements are unclear. `to-tickets` is optional for larger efforts. `implement` requires an agreed scope and approach; `tdd` and `code-review` support implementation and review respectively. `improve-codebase-architecture` is a read-only review that hands agreed directions to `grill-me`/`to-spec`. These skills do not authorize pushing, opening a PR, or merging.

## Build and verify

Run from the repository root in PowerShell:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet test NullByte.slnx
dotnet format NullByte.slnx --verify-no-changes --severity warn
```

Run the affected test project first, then broader checks when practical. Report only commands actually run and results observed.

## Tests

- Tests live with the owning project: `NullByte.Core.Tests`, `NullByte.Scripting.Tests`, `NullByte.Presentation.Tests` (add them as stages land).
- Name tests `MethodName_StateUnderTest_ExpectedBehavior`.
- Put shared setup/fakes/builders in the test project's `Infrastructure/` folder; keep one-off setup local.
- Prefer deterministic tests with a fake clock; avoid wall-clock sleeps.

## Working process

1. Investigate the relevant code, tests and docs first.
2. Ask clarifying questions and agree the goal and approach before changing code for substantial work.
3. Work on a focused feature/fix branch; never commit directly to `master`.
4. Make the smallest coherent change; update tests with the implementation.
5. Commit only when asked or when the invoked workflow grants it; never push, open a PR or merge without explicit approval.
6. Never launch the UI (including `dotnet run --project NullByte.Presentation` or running built UI executables) without the user's explicit approval. Visual inspection is the user's responsibility; do not launch the app to inspect visuals yourself.
7. Update the one owning doc when behavior changes; do not add history or stale specs.
