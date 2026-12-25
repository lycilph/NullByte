# M10 — Persistence

**Status:** Complete  
**Branch:** `feature/visual-architecture-documentation`

This document traces the current save/load implementation from the game-owner thread to the JSON file and back into a replacement runtime. The snapshot is a deliberately bounded durable representation of gameplay state; it is not a memory dump of the running process.

## 1. Boundary and ownership

- **Core** owns the immutable, versioned `GameSnapshot` contract, snapshot capture, subsystem-specific snapshot records, validation, and restoration.
- **GameRuntime / GameEngine** capture the snapshot on the game-owner thread through `GetSaveSnapshotQuery`.
- **Presentation** owns save slots, JSON serialization, filesystem I/O, and the factory that creates a replacement `IGame`.
- **GameSession** is the stable facade used by Presentation and long-lived services. It switches the active runtime and disposes the replaced runtime.

The save adapter does not read mutable Core state directly, and Core does not perform file I/O.

## 2. Capture flow

```mermaid
sequenceDiagram
    actor Player
    participant Terminal as SaveCommands
    participant Service as SaveGameService
    participant Session as GameSession
    participant Runtime as GameRuntime
    participant Engine as GameEngine
    Player->>Terminal: save [slot]
    Terminal->>Service: SaveAsync(session, slot)
    Service->>Session: QueryAsync(GetSaveSnapshotQuery)
    Session->>Runtime: QueryAsync
    Runtime->>Engine: ExecuteQuery on owner thread
    Engine->>Engine: Capture GameSnapshot
    Engine-->>Runtime: Immutable snapshot
    Runtime-->>Service: Snapshot result
    Service->>Service: Serialize JSON to temporary file
    Service->>Service: Move temporary file over slot file
    Service-->>Terminal: Save completed
```

The query executes in the ordinary mailbox, so capture is serialized with commands and simulation. The snapshot is therefore a coherent view of the state at that query's position in the game loop. Serialization and disk access happen after the query returns, off the game-owner thread.

## 3. What the current snapshot contains

The current schema is `GameSnapshot.CurrentVersion == 9`. It includes:

| Snapshot section | Durable data |
|---|---|
| Clock | Elapsed simulation time, speed multiplier and paused state |
| Random | Deterministic random-generator state |
| Player | Money, per-skill experience, home/current server, current directory and discovered servers |
| Servers | Per-server money, security, open ports, root access and backdoor state |
| Filesystem | Virtual files and directories, keyed by server hostname and path |
| Activity | Optional active activity, including kind-specific progress, elapsed time, money and experience/reputation totals |
| Companies | Reputation, employment and rank |
| Factions | Invitation/join state, reputation and favor |
| Augmentations | Installed levels, ordered purchase queue and install count |
| Hardware | Permanent and run-scoped ownership |
| Programs | Owned program IDs |
| Chronicle | Completed rules and unlocks by lifetime, narrative entries/seen state, discoveries, queued dialogue scenes, completed dialogue entries/choices and next entry ID |

Each subsystem owns its snapshot records and capture/restore/validation logic beside its state. `GameSnapshot` composes those records and coordinates top-level validation.

## 4. Data deliberately not persisted

The snapshot is not a complete process checkpoint. In particular, it does not contain:

- Active timed operations (`OperationsState`) or their initiating actors.
- Pending, not-yet-committed events or the event sequence counter.
- The runtime mailbox, queued work items, task completion sources or wake signal.
- The game-loop thread, scheduler subscriptions or runtime lifecycle.
- Running scripts, their collectible assembly load contexts, cancellation sources or script-runner tasks.
- Presentation state such as terminal history, focused controls, view-model state or window/interface selection preferences.

A currently active activity **is** persisted; a timed operation is not. Loading a save captured during an operation therefore restores the durable gameplay state but starts with no active operations. A script that was running when the save was captured is not resumed by loading it.

The presentation preference is stored separately by `SettingsService` under `<LocalAppData>/NullByte/settings.json`; it is not part of the gameplay save.

## 5. Validation and restoration

```mermaid
flowchart TD
    File["Slot JSON file"] --> Deserialize["Deserialize GameSnapshot"]
    Deserialize --> Version{"Version == CurrentVersion (9)?"}
    Version -->|no| Reject["Reject load; keep current runtime"]
    Version -->|yes| Factory["SaveGameService replacement factory"]
    Factory --> Runtime["Construct GameRuntime with GameSetup + snapshot"]
    Runtime --> Engine["Construct GameEngine in restore mode"]
    Engine --> Validate["GameSnapshot.Validate(setup)"]
    Validate --> Valid{"All sections valid?"}
    Valid -->|no| Dispose["Dispose failed replacement if created"]
    Dispose --> Reject
    Valid -->|yes| Restore["Restore subsystem state from snapshot"]
    Restore --> Start["Start replacement game loop"]
    Start --> Ready["Return replacement IGame"]
```

Validation checks the snapshot version and required shape, then delegates to subsystem validators. Examples include:

- Snapshot servers must match the configured server definitions exactly, with no unknown or duplicate hostnames; money, security, ports and root/backdoor combinations must be valid.
- Player home/current servers and current directory must exist; money and the complete skill map must be valid.
- File and directory paths must be normalized and unique without collisions.
- Activity references must resolve to known courses/facilities, companies/ranks, crimes or factions, with valid progress values.
- Company and faction records must be complete and valid against current content.
- Chronicle IDs, rule/unlock IDs, discoveries, queued dialogue nodes, completed entries and choices must be consistent.
- Augmentation levels/queue and hardware/program ownership must reference known content and obey ownership constraints.

The replacement is constructed against the same `GameSetup` and content pack supplied by the application composition root. Static definitions, balance, server topology and content are not duplicated into the save file. Versions 1–8 are rejected; there is no migration path in the current service.

## 6. Load and runtime replacement

```mermaid
sequenceDiagram
    actor Player
    participant Terminal as SaveCommands
    participant Service as SaveGameService
    participant Scripts as ScriptRunner
    participant Session as GameSession
    participant Old as Current IGame
    participant New as Replacement IGame
    Player->>Terminal: load [slot]
    Terminal->>Service: LoadAsync(slot)
    Service->>Service: Read, deserialize, validate and construct replacement
    alt File missing, malformed or invalid
        Service-->>Terminal: Error
        Note over Session,Old: Active runtime and scripts remain unchanged
    else Replacement ready
        Service-->>Terminal: Replacement IGame
        Terminal->>Scripts: CancelAllAsync()
        Scripts-->>Terminal: All tracked scripts completed
        Terminal->>Session: Replace(replacement)
        Session->>Session: Switch active IGame stream
        Session->>Old: Dispose replaced runtime
        Note over Session,New: Commands, queries, views and events now use replacement
        Terminal-->>Player: Loaded slot
    end
```

The order is intentional: `SaveGameService.LoadAsync` constructs the replacement before `SaveCommands.LoadAsync` cancels scripts. A missing, malformed, unsupported or invalid save therefore leaves the current runtime and running scripts untouched. Once a replacement is ready, the terminal cancels and awaits all tracked scripts, then calls `GameSession.Replace`.

The session switches its active observable source before disposing the previous runtime. Long-lived consumers subscribed through the session continue to receive the new runtime's views/events without being recreated. The old runtime is disposed after the switch.

## 7. Save files and slot behavior

- Default slot: `default`.
- Valid slot names: 1–32 ASCII letters/digits, hyphen or underscore (`[A-Za-z0-9_-]{1,32}`).
- Location: `<LocalAppData>/NullByte/saves/<slot>.json`.
- JSON uses web defaults, indented output and camel-case string enums.
- Save writes to a uniquely named temporary file in the save directory, then moves it over the destination. A remaining temporary file is cleaned up in `finally`.
- Loading reads the selected JSON file asynchronously. `ListSlotsAsync` enumerates valid `.json` files off-loop, ignores temporary files and invalid names, and treats a missing directory as an empty list.
- Terminal commands are `save [slot]` and `load [slot]`; both use `default` when omitted.

## 8. Verification and known limits

The Core persistence tests verify snapshot capture, validation, restoration and preservation of gameplay fields. Presentation persistence tests cover slot validation/listing, save/load round trips, malformed and unsupported versions, failed-load non-interference, active-operation reset on load, and cancellation of scripts before runtime replacement.

Known limits:

- No save-version migration, autosave, startup auto-load or dedicated save-slot UI.
- Active operations and running scripts are not resumed.
- The save captures static server state by hostname against the current setup; dynamically created servers are not represented. This is one of the implementation gaps relevant to cloud servers (M9).
- Saves are manual terminal/quick-save actions; this document does not claim crash-safe transactional semantics beyond the temporary-file replacement used by the adapter.

## Source references

### Core
- [GameSnapshot.cs](../../NullByte.Core/Persistence/GameSnapshot.cs)
- [SnapshotValidationContext.cs](../../NullByte.Core/Persistence/SnapshotValidationContext.cs)
- [NetworkSnapshot.cs](../../NullByte.Core/Gameplay/Network/NetworkSnapshot.cs)
- [NetworkState.cs](../../NullByte.Core/Gameplay/Network/NetworkState.cs)
- [PlayerSnapshot.cs](../../NullByte.Core/Gameplay/Player/PlayerSnapshot.cs)
- [ActivitySnapshot.cs](../../NullByte.Core/Gameplay/Activities/ActivitySnapshot.cs)
- [GameEngine.Persistence.cs](../../NullByte.Core/Runtime/GameEngine.Persistence.cs)
- [GameRuntime.cs](../../NullByte.Core/Runtime/GameRuntime.cs)

### Presentation and lifecycle
- [SaveGameService.cs](../../NullByte.Presentation/Persistence/SaveGameService.cs)
- [SaveCommands.cs](../../NullByte.Presentation/Terminal/Commands/SaveCommands.cs)
- [GameSession.cs](../../NullByte.Core/Runtime/GameSession.cs)
- [ScriptRunner.cs](../../NullByte.Presentation/Terminal/ScriptRunner.cs)
- [App.xaml.cs](../../NullByte.Presentation/App.xaml.cs)

### Tests
- [PersistenceTests.cs](../../NullByte.Core.Tests/PersistenceTests.cs)
- [SaveGameServiceTests.cs](../../NullByte.Presentation.Tests/Persistence/SaveGameServiceTests.cs)
- [TerminalPersistenceTests.cs](../../NullByte.Presentation.Tests/Persistence/TerminalPersistenceTests.cs)
