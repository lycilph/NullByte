# NullByte Roadmap

This roadmap tracks the new WPF implementation. The previous console game's milestones describe the `Version0_8` baseline and are not the current development sequence.

The detailed scope and acceptance criteria live in `IMPLEMENTATION_PLAN.md`. Milestones are outcomes, not fixed estimates.

## M0 — Repository reset
**Status: Completed**

- Preserved `Version0_8` as the previous release/reference baseline.
- Cleaned the new development line of the legacy runtime projects and their tests.
- Kept the WPF application as the initial executable project and retained a starter test project.
- Brought the selected WPF shell foundation into the new development line.
- Retained the VS Code extension separately, outside the .NET solution.
- Established the initial build/CI baseline.
- Updated the implementation plan and repository documentation.

**Outcome:** a clean, runnable WPF starting point.

## M1 — WPF application foundation
**Status: Completed**

- Established the application shell, main window and navigation.
- Established MVVM view/view-model composition.
- Established shared styles, themes and resource dictionaries.
- Defined view-model and navigation lifetimes.
- Established application startup, shutdown and error handling.
- Added dependency injection where it improves explicit, testable composition.
- Established the initial visual identity, including the themed window chrome and main application layout.

**Outcome:** a functioning WPF shell with a clear presentation structure and no game-runtime dependency.

## M1.5 — Application settings and terminal foundation
**Status: Completed**

- Added the Settings page and main-menu navigation.
- Added persistent Light/Dark theme selection with immediate application-wide updates.
- Added a themed startup sequence with animated digital rain and a persistent option to skip it.
- Established the initial `NullByte.Core` application-layer project and terminal boundary.
- Added the central terminal surface with transcript, prompt and compact terminal presentation.
- Added Enter-to-submit command input and application-owned terminal session state.
- Added the initial command dispatcher with `help`, `clear` and unknown-command feedback.
- Added tests covering settings persistence, terminal behavior, command dispatch and the terminal view-model path.
- Documented the resulting application/Core boundary and current codebase structure.

**Outcome:** the application has a usable terminal foundation and persistent theme/settings support, while remaining independent of the game runtime.

## M2 — Architectural contracts, Content and ScriptApi
**Status: Completed**

- Established `NullByte.Domain`, `NullByte.Content` and `NullByte.ScriptApi` as separate architectural projects.
- Added the initial authored network content model for servers and undirected connections, with intrinsic validation and focused tests.
- Documented the test infrastructure and `MethodName_StateUnderTest_ExpectedBehavior` test naming conventions, and reorganized existing test setup into project-local `Infrastructure/` folders.
- Added the dependency-free `IScriptApi` marker contract.
- Added architecture tests enforcing the agreed dependency restrictions across Presentation, Core, Domain, Content and ScriptApi.
- Added the shared typed condition-definition tree: AllOf, AnyOf and Not composition, with capability-available and milestone-completed leaves.
- Added progression definitions for capabilities, systems, fact-triggered milestones and programs, plus structural, reference and context-specific condition validation.
- Added focused content tests and project-local test factories under `Infrastructure/`.
- Updated architecture, codebase and implementation-plan documentation; verified the complete solution through green CI.

**Outcome:** the initial architectural boundaries and their automated checks are in place. Content now has network and progression definition foundations, but no runtime progression behavior, gameplay fact vocabulary, content loading, serialization, schema migration or runtime mapping. Narrative definitions and scripting behavior remain future work.

## M3 — Domain foundation
**Status: Completed and merged to `master`**

- Added the `GameState` aggregate root owning a `Player` and `Network`.
- Added decimal money balances and player-owned `AddMoney` / `TrySubtractMoney` operations.
- Added server identity and runtime state, with hostname lookup/uniqueness owned by `Network`.
- Added symmetric undirected network connections.
- Added `NullByte.Domain.Tests` for core domain invariants and operations.
- Used explicit time inputs rather than a Domain wall-clock dependency; deferred random-source abstraction until random gameplay behavior exists.

## M4 — Application layer and lifecycle
**Status: In progress**

- Establish a monotonic game clock with stopped, running and paused states, plus an adjustable game-speed multiplier (default 1.0; zero freezes game-time advancement).
- Use 50 ms fixed simulation steps with an elapsed-time accumulator that retains pending steps and fractional remainder until consumed.
- Run a 16 ms scheduler with a five-step per-update limit; preserve excess backlog for later updates rather than dropping game time.
- Exclude paused and offline time; do not perform catch-up for time spent paused or while the application is closed.
- Give mutable game state a single owner on a dedicated Core game thread; marshal asynchronous UI/script work through `IGameThread.InvokeAsync` and a custom `GameSynchronizationContext`.
- Schedule asynchronous delays against game time and resume awaiting work on the game thread.
- Implement game lifecycle operations and connect the loop to actual Domain simulation.

The clock, accumulator, fixed-step runner, dedicated game thread, synchronization context, game-time delay scheduler and structured diagnostics are implemented on `feature/m4-game-loop-foundation`. Game lifecycle integration, WPF hosting and actual Domain simulation remain.

## M5 — Persistence and Infrastructure

Add versioned save/load, migrations, storage and independent authored-content loading.

## M6 — First playable WPF slice

Deliver a small end-to-end loop: start a game, inspect the world, perform a basic hacking action, receive a reward, and save/reload.

## M7 — Gameplay capability migration

Reconsider and selectively reimplement network/hacking, economy, programs, activities, narrative/progression, cloud servers and prestige capabilities.

## M8 — Content authoring pipeline and editor

Extend Content, adapt authored data and rebuild the editor against the new content model.

## M9 — Scripting runtime

Build a separate runtime against ScriptApi, with explicit restrictions, resource limits and failure handling.

## M10 — External integrations

Reconnect VS Code through a new application-level protocol and reintroduce selected editor workflows.

## M11 — First new-version release

Balance and validate the core loop, save behavior, startup and packaging; capture the release on a `VersionX_Y` branch.

---

## Historical roadmap

The previous implementation's M0–M13 milestones (Core gameplay, console, scripting, persistence, VS Code, activities, narrative and sandbox work) belong to `Version0_8`. They are intentionally not repeated here as current progress. Consult that branch when researching the old implementation.
