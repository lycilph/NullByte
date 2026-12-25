# M11 — Cross-check and reconciliation

**Status:** Complete  
**Branch:** `feature/visual-architecture-documentation`

This milestone is the final source-and-test audit of the visual architecture set. The diagrams describe implemented behavior unless they are explicitly labeled as legacy behavior, an implementation gap or a future integration outline.

## 1. Audit coverage

The audit reviewed the architecture inventory and project map, component and state ownership diagrams, main game loop, script compilation and execution, gameplay flows, cloud-server gap, and the persistence flow added in M10. The primary evidence is the implementation source and its tests, not the wording of earlier design proposals.

| Area | Cross-check focus | Reconciled documentation |
|---|---|---|
| Project/runtime boundaries | Core, ScriptApi, Scripting, Presentation; GameSession, GameRuntime and GameEngine roles | M1–M3 |
| Mutable state and publication | GameState ownership, immutable views, event commit, snapshot boundary | M3–M5 |
| Main game loop | Owner thread, timing, fixed steps, FIFO mailbox, commit and cancellation | M5 |
| Script compilation | Virtual file read, source wrapper, Roslyn emit and diagnostics | M6 |
| Script execution | Collectible load context, adapter, actor identity, operations, cancellation and terminal lifecycle | M7 |
| Gameplay actions | Network, hacking, programs/ports, activities, purchases and prestige | M8 |
| Cloud servers | Legacy v0.8.5 behavior separated from absent rewrite feature | M9 |
| Save/load | Snapshot schema, validation, JSON adapter, script cancellation and session replacement | M10 |

## 2. Cross-cutting facts kept consistent

The following rules are repeated across diagrams only where they help explain a particular flow; M5 and M10 remain the authoritative detailed descriptions of their respective boundaries.

- **One mutation owner:** mutable gameplay state is changed by `GameEngine` on the `GameRuntime` owner thread. Presentation and scripts use typed commands and queries.
- **Views and events differ:** a command result answers its caller; committed events notify observers. A commit builds/publishes the immutable view before publishing its event batch.
- **Feature files are not separate services:** `GameEngine.*.cs` files are partial declarations of one engine class.
- **Timed operations are state, not background tasks:** Core advances them on fixed steps. `OperationWaiter` subscribes to events and awaits a matching operation ID without blocking the game thread.
- **Scripts run outside the game loop:** their Script API adapter sends typed work to Core with `Actor.Script(scriptId)`. Cancellation is cooperative; arbitrary synchronous script code cannot be forcibly interrupted.
- **Activities and operations have different persistence behavior:** the active activity is part of `GameSnapshot`; active timed operations are not.
- **Static setup is external to the snapshot:** server definitions/topology, balance and content are supplied by the `GameSetup` used to create a runtime.
- **Cloud servers are not a current rewrite feature:** M9 records legacy behavior and a target integration outline, not an implemented command flow.

## 3. Explicit implementation/documentation gaps

| Gap or limitation | Where it is recorded | Consequence |
|---|---|---|
| Cloud servers are absent from the current rewrite | M9 | No current purchase/upgrade/rename/query flow; dynamic server persistence is also absent |
| Active timed operations are not saved | M4, M10 | A loaded save has no active operations, even if capture occurred during one |
| Running scripts are not saved or resumed | M7, M10 | Loading a replacement cancels tracked scripts after replacement construction |
| Save versions 1–8 are unsupported | M10 | No automatic migration from older snapshots |
| Cancellation is cooperative | M7 | A synchronous infinite loop can delay script cleanup and graceful replacement/shutdown |
| Successful scripts have no explicit terminal completion message | M7 | The terminal reports output/errors/cancellation, but not a success banner |
| Runtime queue, pending events and event sequence counter are not durable | M4, M10 | Save/load is a gameplay-state restore, not a process checkpoint |

These are intentional disclosures, not claims that the architecture documentation has resolved the underlying product or implementation work.

## 4. Diagram convention review

The set follows the conventions in the architecture README:

- Project/runtime boundaries are labeled.
- State owners are shown separately from views and snapshots.
- Direct calls/dispatch, events and data dependencies use distinct connectors.
- Async waits and cancellation boundaries are explicit where they affect behavior.
- Rejection and exceptional outcomes are not merged into a generic success path.
- Legacy and proposed flows are labeled so they cannot be mistaken for current behavior.
- Mermaid source remains in Markdown; generated wiki output is not edited by hand.

## 5. Verification scope

This is a documentation cross-check against the current feature branch source and existing tests. No production code was changed. No claim is made that the full solution or Mermaid renderer was executed as part of this documentation-only milestone. CI remains the repository-level validation step after a pull request is prepared.

## Source anchors

- [M1 — Codebase inventory](inventory.md)
- [M3 — Component breakdown](components.md)
- [M4 — State ownership](state-ownership.md)
- [M5 — Main game loop](game-loop.md)
- [M6 — Script compilation](script-compilation.md)
- [M7 — Script execution](script-execution.md)
- [M8 — Gameplay flows](gameplay-flows.md)
- [M9 — Cloud server flow](cloud-server-flow.md)
- [M10 — Persistence](persistence.md)
