# NullByte Roadmap

This roadmap tracks the new WPF implementation. The previous console game's milestones describe the `Version0_8` baseline and are not the current development sequence.

The detailed scope and acceptance criteria live in `IMPLEMENTATION_PLAN.md`. Milestones are outcomes, not fixed estimates.

## M0 — Repository reset
<badge>Completed</badge>

- Preserved `Version0_8` as the previous release/reference baseline.
- Cleaned the new development line of the legacy runtime projects and their tests.
- Kept the WPF application as the initial executable project and retained a starter test project.
- Brought the selected WPF shell foundation into the new line.
- Retained the VS Code extension separately, outside the .NET solution.
- Established the initial build/CI baseline.
- Updated the implementation plan and repository documentation.

**Outcome:** a clean, runnable WPF starting point.

## M1 — WPF application foundation
<badge color="info">Next</badge>

- Establish the application shell, main window and navigation.
- Set MVVM conventions and view/view-model composition.
- Establish styles, themes and resource dictionaries.
- Define view-model and navigation lifetimes.
- Establish startup, shutdown and error handling.
- Add dependency injection only where it improves explicit, testable composition.

**Outcome:** a functioning WPF shell with a clear presentation structure and no game-runtime dependency.

## M2 — Architectural contracts, Content and ScriptApi

- Create minimal Domain and Application projects.
- Create standalone Content definitions and validation.
- Define the initial content model from preserved authored data.
- Create the narrow ScriptApi assembly.
- Document and test project-reference rules.

## M3 — Domain foundation

Introduce the minimum game state, player, server, network, economy and deterministic time/randomness seams.

## M4 — Application layer and lifecycle

Implement game creation, lifecycle operations and application use cases. Keep UI interactions behind the application boundary.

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
