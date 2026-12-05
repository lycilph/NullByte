# NullByte Roadmap

This roadmap tracks the new WPF implementation. The previous console game's milestones describe the `Version0_8` baseline and are not the current development sequence.

`IMPLEMENTATION_PLAN.md` is the authoritative source for architectural constraints, detailed scope, implementation steps and acceptance criteria. This file is intentionally limited to milestone outcomes and current progress. Milestones are outcomes, not fixed estimates.

## M0 — Repository reset
**Status: Completed**

Established the WPF development line, preserved `Version0_8` as the historical reference, removed legacy runtime dependencies and created the initial build/CI baseline.

**Outcome:** a clean, runnable WPF starting point.

## M1 — WPF application foundation
**Status: Completed**

Established the WPF shell, navigation, MVVM structure, themes, resources, startup/shutdown and application composition.

**Outcome:** a functioning WPF shell independent of game runtime behavior.

## M1.5 — Application settings and terminal foundation
**Status: Completed**

Added persistent theme settings, the startup sequence, the central terminal surface and the initial Core-owned terminal session and command-dispatch boundary.

**Outcome:** a usable application shell with persistent settings and an application-owned terminal foundation.

## M2 — Architectural contracts, Content and ScriptApi
**Status: Completed**

Established Domain, Content and ScriptApi projects, initial network and progression definition models, content validation, dependency rules and architecture tests.

**Outcome:** the principal project boundaries are established and automatically guarded.

## M3 — Domain foundation
**Status: Completed and merged to `master`**

Introduced the GameState aggregate, Player, Server and Network runtime model with explicit identity, invariants and focused domain tests.

**Outcome:** a small, independently testable runtime domain model.

## M4 — Application layer and lifecycle
**Status: Completed and merged to `master`**

Implemented adjustable game time, fixed-step simulation, the dedicated game thread, synchronization context, game-time scheduler, structured diagnostics and WPF game-session hosting.

**Outcome:** the application owns a running game session without exposing mutable Domain objects to Presentation.

## M5 — Persistence and infrastructure
**Status: Completed and merged to `master`**

Established Infrastructure, versioned save/load with resilient atomic local storage, session integration and developer diagnostics. Added independent loading, versioning and validation of authored network/progression content. Save and content formats are currently v1; unsupported versions are rejected, and actual migration transformations are deferred until historical schemas exist.

**Outcome:** the current game can be saved and restored, and authored content can be loaded independently of live runtime state.

## M5.5 — Runtime and session readiness

**Status: Implemented on PR #117; CI green, awaiting review and merge.**

Asynchronous session shutdown and the internal game-thread execution boundary are implemented. The current branch binds sessions to validated authored network content, persists content identity in save format v2, and rejects saves whose content ID/version do not match. Save v1 files migrate with unknown identity and therefore cannot be restored into a content-bound session. The scheduler now advances only with successfully processed fixed steps; reset and save restoration realign its timeline and discard stale backlog. Final verification remains.

**Outcome:** the runtime lifecycle, content selection and save compatibility rules are explicit and safe enough to support the first gameplay slice.

## M6 — First playable WPF slice
**Status: Planned**

Deliver a small end-to-end gameplay loop: inspect a network, perform a basic hacking action, receive a reward and save/reload.

**Outcome:** a genuinely playable WPF game with a tested vertical slice.

## M7 — Gameplay capability migration
**Status: Planned**

Selectively reimplement gameplay capabilities in coherent slices, guided by playtesting and the needs of the core loop.

**Outcome:** the new game grows through tested gameplay increments rather than bulk migration.

## M8 — Content authoring pipeline and editor
**Status: Planned**

Extend the authored-content model and validation, adapt preserved data and rebuild the content editor against the new Content project.

**Outcome:** content can be authored and maintained independently of the game runtime.

## M9 — Scripting runtime
**Status: Planned**

Introduce a separate scripting runtime against ScriptApi, with explicit restrictions, resource limits, diagnostics and failure containment.

**Outcome:** scripts operate through a deliberately narrow API boundary.

## M10 — External integrations
**Status: Planned**

Reconnect VS Code through a new application-level protocol and selectively restore editor workflows.

**Outcome:** external tooling works against the new architecture.

## M11 — First new-version release
**Status: Planned**

Complete and balance the core loop, validate save compatibility, startup and packaging, and capture the release on a `VersionX_Y` branch.

**Outcome:** a coherent new release rather than a collection of migrated systems.

---

## Historical roadmap

The previous implementation's M0–M13 milestones belong to `Version0_8`. They are intentionally not repeated here as current progress. Consult that branch when researching the old implementation.
