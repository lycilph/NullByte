# M4 — State ownership

**Status:** Draft for review  
**Branch:** `feature/visual-architecture-documentation`

This milestone distinguishes the authoritative mutable game state from its read-only projections, committed event notifications, and durable save representation. The key rule is that gameplay state is owned by `GameEngine` through its `GameState` aggregate and is accessed on the game-owner thread.

## 1. Ownership at a glance

```mermaid
flowchart TB
    subgraph Owner["Game-owner thread — authoritative state boundary"]
        Engine["GameEngine"]
        State["GameState"]
        Feature["Mutable feature state\nNetwork · Player · Files · Operations\nActivities · Companies · Factions\nAugmentations · Hardware · Programs · Chronicle"]
        Pending["Pending GameEvent list"]
        Engine -->|owns| State
        State -->|contains| Feature
        Engine -->|accumulates| Pending
        Engine -->|reads state to build| View["Immutable GameView"]
        Engine -->|captures state| Snapshot["Immutable GameSnapshot"]
    end

    Runtime["GameRuntime"]
    Published["Current + Views stream"]
    Events["Events stream"]
    Save["Presentation save I/O"]

    Runtime -->|executes work on owner thread| Engine
    View -->|GamePublication| Runtime
    Pending -->|sequenced at commit| Events
    Runtime -->|publishes| Published
    Runtime -->|publishes committed events| Events
    Snapshot -->|query result| Runtime
    Runtime -->|returns snapshot| Save
```

The enclosing boundary is important: consumers do not receive references to `GameState` or its mutable feature objects. They interact through commands, queries, immutable views, events, and snapshots.

## 2. Authoritative mutable state

`GameState` is the aggregate root for the live run. Its feature-state properties are get-only references, but the referenced state objects are mutable and are changed by engine handlers and simulation code.

| State owner | Authoritative data examples | Ownership notes |
|---|---|---|
| `NetworkState` / `ServerState` | Server topology and per-server values, access, ports and resources | Server-owned values such as server money live with server state. |
| `PlayerState` | Player money, current/home server, working directory, discovered servers and skill experience | Player-owned values live with the player, rather than in a separate economy aggregate. |
| `FileSystemState` | In-game files and directories | Virtual game filesystem; separate from host save-file I/O. |
| `OperationsState` / `OperationState` | Active timed operations, progress and ownership | Live runtime state; notably not currently included in `GameSnapshot`. |
| `ActivityState` | Current activity and its progress/results | Activity state is included in save snapshots. |
| `CompanyState` / `FactionState` | Employment, ranks, membership and reputation/work state | Separate feature owners coordinated by engine handlers. |
| `ProgramState`, `HardwareState`, `AugmentationState` | Owned progression items and installation/ownership state | Feature state is authoritative; presentation unlocks may be derived. |
| `ChronicleState` | Unlocks, narrative entries, dialogue queue and discovery/completion state | Effective unlock/discovery collections are derived from chronicle state. |
| `DeterministicRandom` | Random generator state | Its state is captured so a restored run can continue deterministically. |
| `GameState` scalars | Simulation speed and paused flag | Read by the engine/runtime clock coordination. |

`BalanceConfig` and `GameContent` are supplied by `GameSetup` and exposed as get-only references on `GameState`. They are configuration/content inputs, not ordinary mutable run-state owners.

There is no separate top-level economy state in this implementation. Player money belongs to `PlayerState`; server money belongs to the corresponding server state. Commands may coordinate changes across owners, but the state remains with the entity that owns it.

## 3. Who may change state

```mermaid
sequenceDiagram
    participant Caller as Presentation / Script / System
    participant Runtime as GameRuntime
    participant Queue as Work mailbox
    participant Engine as GameEngine
    participant State as GameState + feature state
    Caller->>Runtime: SendAsync(command, actor)
    Runtime->>Queue: enqueue typed command
    Runtime->>Engine: execute queued work on owner thread
    Engine->>State: validate and apply handler
    State-->>Engine: accepted/rejected result
    Engine-->>Runtime: commit publication when batch/step requires it
    Runtime-->>Caller: complete command task after publication
    Runtime-->>Caller: publish immutable view/event notifications
```

- External callers submit typed commands through `IGame.SendAsync`; they do not mutate state directly.
- `GameRuntime` serializes queued work onto its dedicated game-owner thread.
- `GameEngine` dispatches the command to a handler. The handler validates the request and applies the state transition to the owning feature state when accepted.
- Simulation advancement also runs through `GameEngine` on the owner thread.
- Event-rule reactions submit a follow-up command as `Actor.System`; the event service is not given a mutable state reference.
- Queries execute through the same owner-thread work queue. They read state and return results; they are not a second mutation channel.

A rejected command can return a failure result without applying its requested transition. An exception in queued work faults that work item; it is not the normal validation/rejection path.

The exact order of elapsed-time advancement, batch execution, commit and task completion is detailed in M5. This diagram focuses on the ownership boundary, not the full loop scheduling contract.

## 4. Read models and published state

The engine builds immutable read models from authoritative state. The aggregate `GameView` currently contains player, operations, unlocks, narrative, optional activity and optional hardware views. Other feature data is available through typed queries returning feature-specific view/result records; do not assume that every feature is embedded in `GameView`.

```mermaid
flowchart LR
    State["GameState\nmutable, owner-thread only"]
    Build["GameEngine view construction\nand query handlers"]
    Aggregate["GameView\nimmutable aggregate"]
    Detail["Feature query results\nimmutable read models"]
    Publication["GamePublication\nview + immutable event batch"]
    Runtime["GameRuntime"]
    Current["Current"]
    Views["Views observable"]

    State -->|project| Build
    Build --> Aggregate
    Build --> Detail
    Aggregate --> Publication
    Publication --> Runtime
    Runtime --> Current
    Runtime --> Views
    Detail -->|query result| Runtime
```

- `GameView` and the feature view records are immutable records; collection-valued projections use immutable collections.
- `GameEngine.Current` is replaced when the engine commits a publication.
- `GameRuntime.Current` is updated with a volatile write, and the same view is emitted on `Views`.
- `GameSession` forwards the current game and switches its observable streams when a replacement game is installed.
- Published views are point-in-time projections. They are not live handles into the underlying mutable state.
- A query result is distinct from the aggregate `GameView`; some screens/API operations request detailed catalogs, profiles, network data or file content on demand.

## 5. Events are notifications, not state

Gameplay handlers append events to the engine's pending event list. At commit, the engine assigns monotonically increasing sequence numbers, clears the pending list and packages the immutable event batch with the newly built view in `GamePublication`. The runtime then emits the view and each event to their respective observable streams.

Events communicate that something happened; they are not the authoritative record of current state and should not be used as a substitute for querying the relevant owner. Event consumers that need to cause a further state transition submit a new command.

## 6. Save snapshots and restoration

`GameSnapshot` is an immutable, versioned persistence representation, not a copy of every in-memory object. `GameState.CaptureSnapshot` explicitly selects which state is durable.

| Captured in snapshot | Not currently captured |
|---|---|
| Clock elapsed time, speed and paused flag | Active timed operations (`OperationsState`) |
| Deterministic random state | Pending, not-yet-committed events |
| Player state | Engine event sequence counter |
| Server/network state | Fixed-step accumulated remainder |
| Files and directories | Runtime queue and queued command/query tasks |
| Current activity | Runtime thread, wake signal and observable subscriptions |
| Companies and factions | Script host/load-context lifecycle |
| Augmentations, hardware and programs | Other process-local coordination state |
| Chronicle state | |

Restoration validates the snapshot against the supplied setup/content, creates a fresh `GameState`, restores the captured feature owners, and constructs a fresh `GameEngine`/runtime. Fields omitted from the snapshot start from the constructor's fresh-state behavior; in particular, active operations are not resumed by this snapshot format.

This is a meaningful distinction between *authoritative while running* and *durable across save/load*. A state object can be authoritative during a session without being persisted.

## 7. State transition summary

| Concern | Owner / boundary |
|---|---|
| Live mutable gameplay state | `GameState` and its feature state objects |
| State transition coordination | `GameEngine` handlers and simulation |
| Serialization of state-changing work | `GameRuntime` owner-thread queue |
| Aggregate read projection | `GameEngine.CreateView` |
| On-demand read projection | Typed query handlers |
| Committed occurrence notifications | `GameEngine` pending events, then `GamePublication` |
| Durable save representation | `GameSnapshot` captured by `GameState` |
| Save-file I/O and runtime replacement | Presentation persistence adapters and `GameSession` |

## Source references

- [GameState.cs](../../NullByte.Core/Runtime/GameState.cs)
- [GameEngine.cs](../../NullByte.Core/Runtime/GameEngine.cs)
- [GameEngine.Persistence.cs](../../NullByte.Core/Runtime/GameEngine.Persistence.cs)
- [GameRuntime.cs](../../NullByte.Core/Runtime/GameRuntime.cs)
- [GamePublication.cs](../../NullByte.Core/Runtime/GamePublication.cs)
- [GameSession.cs](../../NullByte.Core/Runtime/GameSession.cs)
- [GameSnapshot.cs](../../NullByte.Core/Persistence/GameSnapshot.cs)
- [GameView.cs](../../NullByte.Core/Views/GameView.cs)
- [IGame.cs](../../NullByte.Core/Contracts/IGame.cs)
- [GameEvent.cs](../../NullByte.Core/Contracts/GameEvent.cs)

## Review notes

- Confirm the distinction between the aggregate `GameView` and feature-specific query results.
- Confirm that documenting active operations as intentionally non-persistent is the right current behavior; this is what the snapshot type and capture/restore constructors implement today.
- The detailed scheduling/commit ordering belongs to M5; script lifecycle and cancellation interactions belong to M7.
