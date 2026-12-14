# AGENTS.md

Guidance for AI coding agents working in the NullByte repository. Follow this file together with the more detailed project documentation linked below.

## Project direction

NullByte is being rebuilt as a Windows WPF incremental hacking game.

- The current development line is the WPF application in `NullByte.Presentation`.
- The old console implementation is preserved on the `Version0_8` reference/release branch. Use it only to understand legacy behavior; do not copy its architecture into the new implementation.
- M1–M7 and M9 are implemented; M8 is in progress on `feature/m8-facts-content`. M8.1 foundations and M8.3 narrative events/discoveries/delivery are implemented, and M8.2 terminal progression/capability gating is in place. Dialogue, journal, WPF/ScriptApi capability enforcement and remaining persistence/prestige hardening are pending; see `M8_SPECIFICATION.md` for the current slice status.
- Treat the repository implementation as authoritative when it differs from stale documentation or historical code.

Before making a change, consult the relevant sections of:
- `ARCHITECTURE.md` — project boundaries, game ownership, command pipeline and simulation.
- `CODEBASE.md` — current source map and likely implementation locations.
- `DEVELOPMENT.md` — build, test, formatting and workflow conventions.
- `WPF_CONVENTIONS.md` — WPF views, view models, resources, dialogs and navigation.
- `IMPLEMENTATION_PLAN.md`, `ROADMAP.md` and `DECISIONS.md` — milestone scope, status and recorded decisions.
- `NullByte Game Design Document.md` and `NARRATIVE.md` — game and narrative intent when relevant.

Do not read every document for every task. Start with the smallest relevant set, then inspect the implementation and tests.

## Project boundaries

The solution uses these main projects:

| Project | Responsibility |
|---|---|
| `NullByte.Presentation` | WPF executable, views, view models, UI services and composition root |
| `NullByte.Core` | Application/game API, orchestration, command processing, game loop, immutable read models and use cases |
| `NullByte.Domain` | Live game state, entities and synchronous gameplay rules |
| `NullByte.Content` | Authored game definitions, content schema and validation |
| `NullByte.ScriptApi` | Narrow script-facing contracts and immutable DTOs |
| `NullByte.Scripting` | Roslyn compilation, collectible script loading and script execution adapter |
| `NullByte.Infrastructure` | Persistence, filesystem access, content loading and external adapters |

Keep dependencies pointed inward:

- Presentation may depend on Core, Infrastructure and Scripting. It must not access or mutate Domain entities directly.
- Core may depend on Domain. It must not depend on WPF, Presentation, Content or Infrastructure.
- Domain must remain independent of application, UI, persistence and infrastructure concerns.
- Content remains independent of Core and Domain runtime state.
- Infrastructure implements Core-owned ports; Core must not reference Infrastructure.
- Scripting may depend on Core and ScriptApi, but not Domain, Infrastructure or Presentation.
- ScriptApi remains independent of implementation projects.

Architecture tests use ArchUnitNET to enforce dependency rules. Do not weaken or bypass those tests to make an implementation compile; resolve the underlying boundary violation.

## Runtime design rules

- A dedicated Core game-owner thread is the sole owner of mutable live Domain state. All state changes go through the Core game command pipeline.
- External consumers (WPF, terminal, scripts and background services) must not receive mutable Domain references. They read immutable published views or submit typed commands through Core.
- Domain logic is synchronous, deterministic where practical, and thread-agnostic. It must not perform I/O, await tasks, read wall-clock time or know about the game loop.
- Command handlers execute synchronously on the owner thread. They must not perform I/O, block, call back into `IGame`, or notify external observers directly.
- Validate expected rejection conditions before mutating state. Ordinary gameplay rejection is represented by a result, not an exception.
- The runtime does not currently guarantee transactional rollback after partial mutation followed by an exception. Avoid throwing after mutation and keep mutation sequences simple.
- The game loop uses a monotonic scaled clock and fixed-step simulation (50 ms by default, configurable). Preserve bounded command batches and bounded catch-up so command traffic cannot starve simulation.
- Timed operations are runtime-owned and are not currently persisted. Do not serialize tasks, continuations or in-flight operation objects. Running script processes are persisted only as launch records through `IScriptProcessPersistence` and started anew on load; a launch record may also carry the contents of the process's `nb.Storage` dictionary (data the script explicitly stored, DECISIONS ## 48), but never persist script execution state (locals, continuations, pending operations).
- Frequently changing state belongs in immutable `GameDynamicView` snapshots. For the botnet, only lifetime earnings belong in the dynamic view; node count, production, node details and upgrade costs are queried on activation and after botnet commands. On-demand reads use purpose-specific `IGameQuery<TResult>` / `IGameQueryHandler<TQuery,TResult>` pairs through `IGameQueries`; handlers run read-only on the game-owner thread via the shared bounded FIFO mailbox and return immutable DTOs. Durable save snapshots are also captured on demand through that mailbox at a publication boundary; never traverse the full world or filesystem to rebuild a save snapshot on every tick. Never expose mutable Domain objects or block the UI thread.
- Keep facts, ordered Core events, authored progression and narrative deliveries conceptually distinct. Follow the M8 design and existing typed Condition/Fact decisions rather than introducing a generic event-bus or rules framework.

## WPF and MVVM

Follow `WPF_CONVENTIONS.md` for detailed patterns.

- Organize views and view models in separate, feature-aligned folders under `Views/` and `ViewModels/`.
- Use CommunityToolkit.Mvvm for observable properties and commands where appropriate.
- Views own layout, bindings and visual presentation. View models adapt application contracts and expose presentation state; neither owns game rules.
- Keep code-behind limited to WPF-specific behavior that genuinely requires a view or element (for example focus management or view-scoped animation).
- Register view-model-to-view mappings through the shared data-template resources. Keep view resolution in WPF, not Core.
- Keep theme-aware brushes in the theme dictionaries and use `DynamicResource` for values that must respond to theme changes.
- Keep MahApps-specific dialog types and behavior inside the WPF dialog service/views. View models should use the application-facing dialog abstraction and await its asynchronous APIs.
- Keep shell-wide shortcuts at the shell level.
- Do not introduce folders, controls, services or abstractions solely because they are common in other WPF applications. Add them when there is a concrete reuse or responsibility.

## Coding conventions

- Nullable reference types and implicit usings are enabled.
- Prefer small, explicit types and the simplest design that satisfies a demonstrated requirement.
- Avoid speculative abstractions, generic frameworks and unrelated cleanup.
- Keep application orchestration in Core, rules in Domain, adapters in Infrastructure, authored definitions in Content, and visual behavior in Presentation.
- Use Microsoft.Extensions.Logging abstractions in Core. Configure providers at the executable host; prefer structured fields and avoid routine per-tick informational logging.
- Preserve cancellation, ownership, ordering and publication semantics when changing asynchronous or game-loop code.
- Do not silently change public contracts, save compatibility, content identity rules or milestone scope. Record meaningful architectural decisions in `DECISIONS.md`.

## Tests

Place tests in the test project corresponding to the layer that owns the behavior:

- `NullByte.Core.Tests`
- `NullByte.Domain.Tests`
- `NullByte.Content.Tests`
- `NullByte.Infrastructure.Tests`
- `NullByte.Presentation.Tests`
- `NullByte.Scripting.Tests`
- `Architecture.Tests`

Test names must follow:

```text
MethodName_StateUnderTest_ExpectedBehavior
```

Every test project must contain a project-local `Infrastructure/` folder for reusable setup such as harnesses, fixtures, builders, factories and shared fakes.

- Keep one-off setup in the test that uses it.
- Keep test infrastructure scoped to its test project unless a real cross-project need justifies sharing.
- Infrastructure folders contain support code, not test cases or assertions.
- Test observable behavior and place the test at the layer that owns that behavior.
- Prefer deterministic tests with controlled time; avoid wall-clock sleeps.
- Add integration tests when a guarantee spans multiple layers.
- Preserve architecture tests and add/update them when introducing a new dependency boundary.

## Build and verification

Run commands from the repository root in PowerShell. The WPF application requires Windows and the .NET 11 SDK.

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet test NullByte.slnx
dotnet format NullByte.slnx --verify-no-changes --severity warn
dotnet run --project NullByte.Presentation
```

For a focused change, run the affected test project first, then the full solution checks when practical. CI runs restore, formatting verification, Release build and tests on Windows.

The separately maintained `NullByte.vscode/` extension is not part of the .NET solution or current WPF integration. Do not modify or run its workflow unless the task specifically concerns that extension.

## Documentation

- Root-level Markdown files are the documentation source of truth.
- `wiki/` is generated output. Do not edit it manually; update the root-level source and let the wiki workflow publish the copy.
- Update `ARCHITECTURE.md`, `CODEBASE.md`, `ROADMAP.md`, `DECISIONS.md` or `IMPLEMENTATION_PLAN.md` when a change materially affects architecture, source structure, decisions or milestone status.
- Keep documentation factual: distinguish implemented behavior from planned work and known limitations.

## Working process

1. Clarify expected behavior and acceptance criteria before substantial architectural or player-visible changes.
2. Identify the owning project/layer and inspect its existing implementation and tests.
3. Propose a small design/implementation plan when the change crosses boundaries or affects architecture.
4. Implement the smallest coherent change; avoid unrelated refactoring.
5. Add or update tests alongside the implementation.
6. Review project references, cancellation and threading behavior, error handling, and public contracts.
7. Run relevant tests, formatting and build checks.
8. Inspect the final diff for unrelated changes and update documentation when needed.

## Git workflow

- Use a focused feature branch for each discrete change.
- Do not commit directly to `master`.
- Never merge a branch or pull request into `master` without explicit user approval.
- Do not create a commit or open a pull request unless the user has asked for that step.
- Keep commits scoped to the requested work and avoid bundling unrelated changes.
