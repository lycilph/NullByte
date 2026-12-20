# Persistence Slice Specification

**Status:** Implemented (validation slice)
**Area:** Rewrite stage 3 — save/load validation slice
**Scope:** A versioned Core save-snapshot query, JSON save/load adapter in Presentation, runtime replacement through a game session, and terminal `save` / `load` commands. No autosave, save UI, content JSON loading, or save migration.

## Context and problem

The rewrite has a working game loop, commands/queries/views/events, a playable network/filesystem/hacking slice, scripting and a narrow narrative slice. State currently exists only in memory. The agreed persistence boundary in `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md` section 9 has not been demonstrated in running code.

This slice proves the smallest end-to-end persistence path under the new architecture:

1. A save request is a read-only query executed on the game-owner thread, returning an immutable snapshot.
2. JSON serialization and file I/O happen off-loop in a Presentation adapter.
3. Loading deserializes and validates a replacement runtime off-loop, then swaps it into the active session.
4. The terminal and view models remain attached to the session and observe the replacement game.

## Goals and non-goals

### Goals

- Add an immutable, versioned Core `GameSnapshot` DTO and `GetSaveSnapshotQuery` that capture all currently durable mutable state at a batch boundary.
- Add a Core runtime construction path that restores a `GameSnapshot` into a fresh runtime before its loop starts.
- Add a minimal `IGameSession` / `GameSession` wrapper that forwards `IGame` streams and commands across runtime replacement and disposes the replaced runtime.
- Add a Presentation save adapter that validates slot names, reads/writes versioned JSON files off-loop, and validates the snapshot before constructing a replacement runtime.
- Add terminal `save [slot]` and `load [slot]` commands using the default slot `default`.
- Prove round-trip fidelity, invalid-load safety, deterministic continuation and session replacement with tests.

### Non-goals

- Save migration, old-save compatibility, or a general serializer/restorer/validation framework.
- Persisting active timed operations or in-flight scripts. A load starts with no active operations; load cancels in-flight scripts.
- Autosave, save-slot pickers, settings UI, startup auto-load, or save deletion UI.
- JSON content loading, dialogue persistence, prestige/run reset, botnet, activities or other unimplemented systems.
- Deep referential validation beyond the basic shape checks listed below.
- New gameplay events or changes to existing gameplay commands.

## User-visible behavior

### Save

- `save` saves to slot `default`; `save <slot>` saves to the named slot.
- Slot names are 1–32 characters from `[A-Za-z0-9_-]`. Invalid names return a terminal error and perform no I/O.
- Saves are stored as `<LocalAppData>/NullByte/saves/<slot>.json`.
- On success, the terminal returns a system line confirming the slot. On write failure, it returns an error line and leaves the game running.
- The save captures state as of the query's execution on the game loop: player money/experience/location and discovered servers; server money/security; all virtual files and directories; narrative entries/seen flags; completed rules for both scopes; next narrative entry ID; random generator state; and clock elapsed/speed/paused state.
- Active timed operations are not saved. Saving while an operation is active succeeds, and loading that save later has no active operations.
- Successful save performs no game-state mutation and emits no gameplay events.

### Load

- `load` loads slot `default`; `load <slot>` loads the named slot.
- A missing slot, malformed JSON, unsupported version or invalid snapshot returns an error line. The current game continues unchanged.
- A successful load replaces the active runtime with a new runtime restored from the snapshot. The session's `Current`, `Clock`, `Views` and `Events` now refer to the replacement; view models and terminal continue working without being recreated.
- After load, `status`, `ls`, `cat`, `journal`, `ops`, `save` and other terminal commands reflect the restored state.
- Loading is performed only after the replacement runtime has been fully constructed and validated. If construction or validation fails, the old runtime is not disposed or replaced.
- Loading cancels any in-flight scripts before swapping. No script or timed operation crosses the load boundary.
- The replacement runtime's event sequence starts fresh; event sequence numbers are not persisted.
- The restored clock includes elapsed simulation time, speed and paused state. Restored random state must produce the same subsequent deterministic outcomes as the saved runtime.

### Errors

The terminal reports these as `TerminalEntryKind.Error` lines:

- invalid slot name;
- save write failure (`Save failed: ...`);
- missing slot (`Save slot '<slot>' was not found.`);
- malformed or incompatible save (`Load failed: ...`).

## Architecture and ownership

### Core

- `NullByte.Core/Persistence/GameSnapshot.cs` defines the immutable save DTO with `Version = 1` and nested records for clock, player, server dynamic state, files, directories, progression, narrative entries and random state. `GetSaveSnapshotQuery : IQuery<GameSnapshot>` lives beside it.
- `GameEngine` handles `GetSaveSnapshotQuery` by reading `GameState` plus its elapsed clock and returning a new snapshot. It does not serialize or touch files.
- Core adds a snapshot-restoring `GameState` / `GameEngine` construction path and a public `GameRuntime(GameSetup setup, GameLoopOptions options, GameSnapshot snapshot)` constructor plus the existing internal test seam with fake time/scheduler. Restoration occurs before the owner thread starts.
- Snapshot shape validation runs in Core during construction and throws before a runtime is exposed. It checks: supported version; server hostnames match the setup exactly with no duplicates; player home/current/discovered servers exist; current directory is normalized and exists on the current server; money/experience are valid; server money/security are within setup bounds; file and directory paths are normalized, unique, reference known servers, and do not collide; progression entry IDs are unique with `NextEntryId` greater than every entry ID; rule IDs/text are non-empty; clock speed/elapsed are valid.
- Static network definitions (links, server caps, difficulty, requirements, balance and content) come from the `GameSetup` used to build the replacement runtime. The snapshot stores only per-server mutable money/security plus all other mutable state. A snapshot whose server set does not match the setup fails load.
- `NullByte.Core/Contracts/IGameSession.cs` and `NullByte.Core/Runtime/GameSession.cs` provide the minimal session wrapper. It implements `IGame`, exposes `Active` and `Replace(IGame)`, uses Rx switching so `Views`/`Events` follow the active game, and disposes the replaced runtime after switching. It does not add a new broadcast mechanism.
- No I/O, JSON dependency or WPF reference enters Core.

### Presentation

- `NullByte.Presentation/Persistence/SaveGameService.cs` owns slot validation, paths, `System.Text.Json` serialization, JSON read/write and replacement runtime construction. It takes a save root and a factory `GameSnapshot -> IGame`; tests inject a temporary directory and fake-clock factory.
- JSON uses a single versioned object matching `GameSnapshot`, camelCase properties and string enum values. Writes are atomic (write temporary file then replace target). No migration is attempted.
- `SaveGameService.SaveAsync(IGame, slot, ct)` sends `GetSaveSnapshotQuery` and writes the returned snapshot off-loop. `LoadAsync(slot, ct)` reads/validates the file, checks the version, constructs a replacement runtime through the factory, and returns it without swapping. The caller swaps only after success.
- `App` creates `GameSession` around the initial `GameRuntime`; view models, `ProgressionRuleService`, `ScriptHost` and `CommandTerminal` bind to the session. On load, the terminal calls `LoadAsync` to construct and validate the replacement, then cancels and awaits in-flight scripts, then calls `GameSession.Replace`. Failed loads do not cancel scripts.
- Terminal persistence commands live with the other terminal command handlers and are listed in `help`. Existing non-persistence terminal construction remains valid; persistence commands require the session and save service.

## Implementation phases

1. **Core snapshot model and capture** — add `GameSnapshot`, `GetSaveSnapshotQuery`, state capture helpers and query dispatch; test capture of each state section and immutability.
2. **Core restore path** — add snapshot validation, `GameState` restore, `GameEngine`/`GameRuntime` snapshot constructors; test round-trip and deterministic continuation.
3. **Session wrapper** — add `IGameSession` / `GameSession`; test stream switching, command/query forwarding and disposal of the replaced runtime.
4. **Presentation save adapter** — add `SaveGameService`, slot rules, atomic JSON I/O and error handling; test round-trip, malformed/unsupported saves and missing slots.
5. **Terminal and composition** — add `save` / `load` commands, script cancellation on load, wire `App` to the session and save service; test end-to-end save/load and failed-load safety.

## Acceptance criteria

- A runtime with changed money/experience/location/discovered servers, modified server money/security, created/deleted files and directories, narrative entries with seen flags, completed rules, non-default clock state and advanced random state saves and loads to an equivalent `GameView`, profile, network details and filesystem contents.
- `GetSaveSnapshotQuery` executes only on the loop and returns an immutable snapshot unaffected by later mutations.
- JSON written by `SaveGameService` contains a `version` and can be read back into the same snapshot; version mismatch and malformed JSON fail with clear errors.
- Loading a valid save constructs a new runtime and swaps it into `GameSession`; the old runtime is disposed, and session subscribers receive the replacement view/clock.
- Loading a missing, malformed, wrong-version or shape-invalid save leaves `GameSession.Active` and the current game state unchanged.
- Saving during an active operation succeeds and the loaded runtime has no active operations.
- Two runtimes restored from the same snapshot and advanced with identical inputs produce identical deterministic hack outcomes.
- In-flight scripts are canceled and awaited before swapping, and no script receives events from the replacement runtime.
- Terminal `save`, `save <slot>`, `load`, `load <slot>`, usage errors, invalid slot errors and failure messages behave as described; `help` lists both commands.
- Existing Core, Scripting and Presentation tests continue to pass.

## Verification and documentation

- Core tests: snapshot capture, immutability, restore round-trip, shape validation failures, clock/random continuation, session switching and disposal.
- Presentation tests: JSON round-trip, atomic write behavior where practical, invalid JSON/version/slot failures, failed-load leaves current runtime unchanged, terminal save/load end-to-end with fake time and temporary save root.
- Update `Docs/ARCHITECTURE.md` persistence boundary from planned to implemented and describe the session/save adapter. Update `Docs/GAMEPLAY.md` terminal section with `save` / `load` behavior. No WPF doc change unless the shell composition changes visibly.

## Open questions and risks

- Active operations and scripts are intentionally discarded on load. If playtesting needs persisted timed progress, that requires a later snapshot section and version bump.
- Named slots are implemented as simple validated file names; no slot listing or UI is included. Startup auto-load and autosave remain deferred.
- Because topology and static definitions come from `GameSetup`, changing the starter setup or balance/content catalogs makes older snapshots fail validation rather than migrate. This is acceptable under the proposal's no-compatibility rule.
- `GameSession` stream switching must cancel scripts before calling `Replace`; otherwise a waiting script could observe events from the new runtime with reset operation IDs.
