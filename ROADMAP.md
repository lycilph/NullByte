# NullByte Roadmap

This roadmap tracks the new WPF runtime architecture. The previous console game's milestones belong to `Version0_8` and are not the current sequence.

`IMPLEMENTATION_PLAN.md` is authoritative for milestone scope and acceptance criteria. `ARCHITECTURE.md` describes current architecture. The M1–M10 sequence below starts the new game-runtime work; earlier WPF shell/domain/content milestones are completed foundations, not part of this new numbering.

## Existing foundations

<details>
<summary>Completed before the runtime restart</summary>

- WPF application shell, navigation, themes, startup experience and terminal presentation.
- Core-owned terminal session and presentation-neutral terminal dispatcher.
- Domain foundation: GameState, Player, Network, Server and stable ServerId.
- Content and ScriptApi project boundaries with architecture tests.
- Authored network/progression definitions and validation.
- Infrastructure save serialization/storage and authored-content loading/adaptation.
- Existing build, formatting, test and wiki synchronization workflows.

</details>

**Current implementation status:** M1–M9 are implemented, including the complete M8 progression, facts and narrative runtime (M8.1–M8.6: capability enforcement, journal and persistence/prestige hardening). See `IMPLEMENTATION_PLAN.md` for milestone scope and acceptance criteria. Transactional rollback for partially mutating failed commands, simulation steps or fact processing is not provided; see `ARCHITECTURE.md`.

## M1 — Game runtime contract and command pipeline
**Status: Complete**

Scope and acceptance criteria: `IMPLEMENTATION_PLAN.md` §6 (M1).

## M2 — Tick processing, game clock and simulation
**Status: Complete**

Scope and acceptance criteria: `IMPLEMENTATION_PLAN.md` §6 (M2).

## M3 — Timed operations and first gameplay vertical slice
**Status: Complete**

Scope and acceptance criteria: `IMPLEMENTATION_PLAN.md` §6 (M3).

## M4 — Minimal scripting framework and architecture validation
**Status: Complete**

Scope and acceptance criteria: `IMPLEMENTATION_PLAN.md` §6 (M4).

## M5 — Persistence and restoration
**Status: Complete**

Scope and acceptance criteria: `IMPLEMENTATION_PLAN.md` §6 (M5).

## M6 — Terminal command infrastructure
**Status: Complete**

Scope and acceptance criteria: `IMPLEMENTATION_PLAN.md` §6 (M6).

## M7 — Gameplay feature port
**Status: Complete**

Scope and acceptance criteria: `IMPLEMENTATION_PLAN.md` §6 (M7).

### M7.1 — Player network state and navigation
**Status: Complete**

### M7.2 — Server actions
**Status: Complete**

### M7.3 — Programs and network map
**Status: Complete**

### M7.4 — Virtual file system and file commands
**Status: Complete**

### M7.5 — AvalonEdit workspace and virtual file integration
**Status: Complete**

### M7.6 — Botnet
**Status: Complete**

### M7.7 — Cloud Servers
**Status: Complete**

### M7.8 — Work, Study, Training and Crime
**Status: Complete**

### M7.9 — Factions and Faction Work
**Status: Complete**

## M8 — Progression, facts and narrative runtime
**Status: Complete**

Scope and acceptance criteria: `IMPLEMENTATION_PLAN.md` §6 (M8). The historical design record is retained in `M8_SPECIFICATION.md`.

## M9 — Scripting and extended gameplay
**Status: Complete**

Scope and acceptance criteria: `IMPLEMENTATION_PLAN.md` §6 (M9).

## M10 — Content tooling and external integrations
**Status: Planned**

Scope: `IMPLEMENTATION_PLAN.md` §6 (M10).

---

## Historical roadmap

The previous implementation's milestones belong to `Version0_8`. Consult that branch when researching the old console implementation.
