# Scripting Runtime Parity

> **Historical:** Retained for design history only. This file is not an active specification; current behavior is documented in `Docs/`.

**Status:** Historical — implemented
**Owning projects:** `NullByte.Core`, `NullByte.ScriptApi`, `NullByte.Scripting`, `NullByte.Presentation`
**Scope:** Restore the full runtime scripting behavior of the old `v0.8.5` implementation on the simplified rewrite architecture: the complete `ScriptApi` surface, compilation/includes/analyzers, script process lifecycle, RAM accounting, process-local storage, terminal script commands, and save/load process persistence.
**Related docs:** `Docs/ARCHITECTURE.md`, `Docs/GAMEPLAY.md`, `Docs/DEVELOPMENT.md`, `Docs/WPF.md`; historical reference branch `version0_8_5`.

## 1. Context and problem

The simplified rewrite currently contains only a validation slice of scripting:

- `ScriptHost.RunAsync` compiles and runs one in-memory source buffer;
- `IScriptApi` exposes only `Print`, `GetPlayerAsync`, `HackAsync`, `GrowAsync`, `WeakenAsync`, `BackdoorAsync` and a small `Botnet` API;
- terminal `run <path>` starts an untracked background run with one thread and no arguments;
- there is no process table, PID, RAM reservation, `nb.Storage`, `#include`, static RAM analysis, security analyzer, process management commands, or script persistence.

The old `v0.8.5` implementation had a complete scripting runtime. Scripts lived as files in the virtual file system, compiled with `#include` libraries and analyzers, ran as identified processes with arguments, threads, RAM reservations and per-process storage, appeared in `ps`/`free`/`mem`, could be killed, were saved as launch records and restarted after load with their storage restored, and controlled the game through a broad async `ScriptApi` surface.

This specification ports that runtime onto the rewritten architecture. All existing hard invariants remain authoritative (see `AGENTS.md` and `Docs/ARCHITECTURE.md`): only the game-owner loop mutates gameplay state through typed commands, handlers are synchronous and perform no I/O, reads return immutable snapshots or query results, and `Core` never references `Scripting` or Roslyn.

## 2. Goals and non-goals

### Goals

- Restore the old structured `ScriptApi` surface and behavior, replacing the current minimal root methods rather than keeping compatibility shims.
- Restore script compilation from virtual files with `#include` resolution, structured diagnostics, static RAM costing, security/cooperative-loop analyzers and content-addressed caching.
- Make script process state, PIDs, RAM reservations and process-local storage authoritative in `Core`, with execution infrastructure in `NullByte.Scripting`.
- Restore terminal `run`, `mem`, `free`, `ps`, `kill` and `killall`, including arguments, `-t <threads>`, diagnostics, process output and capability gates.
- Persist running script launch records and `nb.Storage`; restart persisted scripts after load and startup restore; cancel scripts on session replacement, new game and prestige.
- Keep tutorial rules, first-script unlock behavior, capability gates, discovery semantics and existing gameplay rules intact.
- Cover the restored behavior with deterministic tests in the owning test projects.

### Non-goals

- Editor/language-service integration, completions/hover/signature help/definition and the VS Code extension. These remain a follow-up.
- Per-process output logs, `Print`/`TPrint` splitting, terminal `tail`, a Process Logs page and named script queues. These are separate follow-ups.
- Restoring legacy `NullByte.*` projects, old save/content compatibility, or compatibility shims for the old minimal root `ScriptApi` methods.
- New Enhanced UI pages for scripts.
- Persisting execution state (locals, continuations, pending operations, timers or PIDs). Only launch records and explicit `nb.Storage` values are persisted.
- Offline progression, script sandbox hardening beyond the existing analyzer guardrails, or transactional rollback.

## 3. User-visible behavior

### 3.1 Script API conventions

`IScriptApi` and its sub-interfaces restore the old `v0.8.5` contract names, signatures and immutable DTOs:

- Root members: `Args`, `Player`, `Files`, `Botnet`, `Cloud`, `Activities`, `Factions`, `Augmentations`, `Server`, `Network`, `Process`, `Storage`, `Print(object?)`, `SleepAsync(TimeSpan)`.
- `[RamCost]` is restored on API members. The static RAM calculation uses the legacy base cost `1.6 GB` plus each distinct API member's legacy cost:

| API members | RAM cost (GB) |
|---|---:|
| `Print`, `SleepAsync`, `Storage` | `0.1` |
| `Server.HackAsync`/`GrowAsync`/`WeakenAsync`/`BackdoorAsync` | `1.7` |
| `Server.NukeAsync`/`OpenPortAsync` | `0.05` |
| `Server` read methods | `0.1` |
| `Network.ScanAsync` / `ConnectAsync` | `0.2` / `0.5` |
| `Process.RunAsync` / `ExecAsync` / `PsAsync` / `Kill` / `KillAll` / `ScriptRunningAsync` / `GetScriptRamAsync` | `1.0` / `1.3` / `0.2` / `0.5` / `0.5` / `1.0` / `0.1` |
| `Files.ListAsync`/`ReadAsync` / `WriteAsync` / `DeleteAsync` / `MoveAsync` / `CopyAsync` | `0.2` / `0.5` / `0.6` / `0.1` / `0.6` |
| `Activities.WorkAsync`/`StudyAsync`/`TrainAsync`/`CrimeAsync` | `2.0` |
| `Activities.StopAsync`/`GetStatusAsync` / `GetSkillLevelAsync` / `GetCrimeChanceAsync`/`GetReputationAsync`/`GetJobAsync` / list methods | `1.0` / `0.1` / `0.5` / `0.2` |
| `Factions` list methods / `GetInfoAsync` / `GetReputationAsync`/`GetFavorAsync` | `0.2` / `0.5` / `0.3` |
| `Augmentations` list methods / `GetOfferedAsync`/`GetPriceAsync`/`GetReputationRequirementAsync` / `GetInfoAsync` / `GetInstallCountAsync` | `0.2` / `0.3` / `0.5` / `0.1` |
| `Cloud.GetServersAsync` / `GetServerAsync`/`GetServerCostAsync`/`GetUpgradeCostAsync` / `PurchaseAsync`/`UpgradeAsync` / `RenameAsync` | `0.5` / `0.2` / `1.0` / `0.5` |
| `Botnet` methods | `0.5` |
| `Player.GetSkillsAsync` | `0.1` |

- **Hostname targeting:** an empty/default `hostname` targets the server hosting the current script process. Ephemeral source runs without a host target the player's current server. An explicit hostname is trimmed and resolved case-insensitively among discovered servers; unknown or undiscovered servers throw `ScriptApiException("server-not-found", ...)`. Targeting does not move the player's current server or directory.
- **Threads:** a timed server action requires `threads >= 1` (`invalid-threads` otherwise). For a running process the effective thread count is `max(requested, process launch threads)`; command handlers retain their existing upper bound and rejection behavior.
- **Errors:** command rejections throw `ScriptApiException` with the Core rejection code and message. Capability failures use the rewrite's existing `unlock-required` code at both Core gates and adapter checks. Cancellation and canceled operations surface as `OperationCanceledException`. Result-style APIs — botnet/cloud actions, activity starts, crime outcome, file boolean operations, and process `Run`/`Exec`/`Kill`/`KillAll`/`ScriptRunning`/`GetScriptRam` — report expected gameplay failures in their return value as in the old API. Missing file reads and missing optional lookups return `null`/`false` as documented below.
- **Name matching:** activity, company, career, crime, faction, augmentation and skill names match catalogue IDs or display names case-insensitively after trimming; unknown required names throw a stable `ScriptApiException` code (`activity-definition-not-found`, `unknown-faction`, `unknown-augmentation`, `unknown-skill`, `invalid-argument`).
- **Cancellation:** every async call observes the process token before and after awaiting; cancellation is terminal for API use.

### 3.2 Script API sub-surfaces

| Surface | Restored behavior |
|---|---|
| `Player` | `Money` reads the current player view and requires `player.profile`. `GetSkillsAsync` returns all six skills with level and experience. |
| `Server` | `HackAsync`, `GrowAsync`, `WeakenAsync`, `BackdoorAsync`, `NukeAsync`, `OpenPortAsync` submit targeted commands and wait for operation completion, cancellation or rejection. Result DTOs match the old contracts (`Hostname`, `Succeeded`, `MoneyTransferred`, `SecurityAfter`, `MoneyGrown`, `SecurityReduced`, `OpenedPorts`, `RequiredPorts`). Read methods return server money/max money, security/min security, required hacking level, required ports, port statuses, max RAM, used RAM and root access. Server reads require `network.inspect`; used RAM requires `scripts.inspect`. |
| `Network` | `ScanAsync(hostname = "")` returns the discovered connected hostnames of the target server in case-insensitive order without discovering new servers and requires `network.scan`. `ConnectAsync(hostname)` submits the existing connect command (moving the player) and requires `network.connect` and the Core gate. |
| `Files` | Paths are server-root-relative virtual paths. `ListAsync` returns every file path recursively, sorted; `ReadAsync` returns content or `null` for missing files/directories; `WriteAsync` creates missing parent directories and returns false for invalid paths, directories or missing content; `DeleteAsync` deletes a file; `MoveAsync` moves/renames to a new path creating missing destination directories and returns false if source missing or destination exists; `CopyAsync` copies files from one discovered server to another preserving paths, pre-validates all paths and overwrites existing destination files (returns false for known file rejections). Unknown/undiscovered servers still throw `ScriptApiException`. Reads use non-mutating queries and do not record discoveries or emit `FileRead`; mutations emit the standard `FileCreated`/`FileModified`/`FileDeleted` events. Read/list require `files.read`; mutations require `files.manage`. |
| `Botnet` | Restores `NumberOfNodesAsync`, `PurchaseNodeAsync`, `GetNodeStatsAsync`, `GetNextNodeCostAsync`, `GetLevelUpgradeCostAsync`, `GetRamUpgradeCostAsync`, `GetCoreUpgradeCostAsync`, `UpgradeLevelAsync`, `UpgradeRamAsync`, `UpgradeCoreAsync` and result DTOs (`ScriptBotnetActionResult`, `ScriptBotnetNodeInfo`). Reads require `botnet.inspect`; purchases/upgrades rely on Core gates and return failure results instead of throwing for gameplay rejection. Missing node index for stats throws `index-out-of-range`. |
| `Cloud` | Restores `GetServersAsync`, `GetServerAsync`, `GetServerCostAsync(ram = 8)`, `GetUpgradeCostAsync(hostname)`, `PurchaseAsync(hostname, ram = 8)`, `UpgradeAsync(hostname)`, `RenameAsync(hostname, newHostname)`, `ScriptCloudServerInfo` and `ScriptCloudActionResult`. Reads require `cloud.inspect`; actions return failure results for rejections; unsupported RAM tier for `GetServerCostAsync` throws `invalid-ram-tier`. `UsedRam` is reported only with `scripts.inspect` and is `0` otherwise. |
| `Activities` | Restores `WorkAsync`, `StudyAsync`, `TrainAsync`, `CrimeAsync`, `StopAsync`, `GetStatusAsync`, `GetSkillLevelAsync`, `GetCrimeChanceAsync`, `GetReputationAsync`, `GetJobAsync`, `GetCrimesAsync`, `GetCoursesAsync`, `GetCompaniesAsync` and old result DTOs. Script-started work/study/training/crime always use `ActivityMode.Background`, never taking over a focused activity. Study/training choose the cheapest eligible facility when omitted. `CrimeAsync` starts a single background crime attempt (Core gains a one-shot crime mode) and waits on game-time completion or stop without wall-clock polling, returning started/completed/succeeded/chance/money/per-skill experience/message/code; a blocked start returns `Started = false` with its code. `GetStatusAsync` returns null when idle and otherwise kind (`study`, `train`, `work`, `crime`), description, background flag, elapsed, net money, total experience and attempts/successes. Activity reads use `activities.manage`; starting/stopping commands use their existing Core gates. |
| `Factions` | Read-only `GetFactionsAsync`, `GetInvitationsAsync` (invited and not joined), `GetJoinedAsync`, `GetInfoAsync`, `GetReputationAsync`, `GetFavorAsync` with old DTOs; requires `factions.inspect`. |
| `Augmentations` | Read-only `GetAugmentationsAsync`, `GetInstalledAsync`, `GetQueuedAsync`, `GetOfferedAsync`, `GetInfoAsync`, `GetPriceAsync`, `GetReputationRequirementAsync`, `GetInstallCountAsync` with old DTOs; requires `augmentations.inspect`. Effect keys are lower camel-case `AugmentationModifier` names. |
| `Process` | Restores `RunAsync(filename, args...)`, `ExecAsync(filename, hostname, args...)`, `PsAsync(hostname = "")`, `Kill(pid)`, `KillAll()`, `ScriptRunningAsync(filename, hostname = "")`, `GetScriptRamAsync(filename, hostname = "")`. Child scripts inherit the parent launch thread count as their thread minimum; runtime-relative script paths are normalized and resolved as in the old implementation. `RunAsync` targets the process host; `ExecAsync` requires a hostname. Failures return `0`/`false`/`0`; successful launches return the new PID. `PsAsync` lists running processes on the target host; `Kill`/`KillAll` cancel matching running processes and return whether/how many were killed. Requires `scripts.execute` for launches, `scripts.inspect` for inspection/measurement and `scripts.control` for killing. |
| `Storage` | Restores the old process-local synchronous `IDictionary<string, object?>`: values are normalized and deep-cloned on write/read; null, strings, booleans, integral values (`int`/smaller → `int`, `long` → `long`), finite floating-point values (→ `double`), nested lists and string-keyed dictionaries are allowed; nested depth is limited to 32; cycles, non-finite numbers and unsupported objects throw `invalid-storage-value`; null/empty keys throw `invalid-storage-key`; missing indexer reads throw `KeyNotFoundException`. Storage is owned by the process and discarded when the process is no longer running; child processes start empty. |
| `Print` and `SleepAsync` | `Print(value)` writes `value?.ToString() ?? ""` as one terminal output line, checking cancellation before publication; observer failures never fault the script. `SleepAsync(duration)` rejects non-positive/non-finite durations with `invalid-duration` and waits on a pause/speed-aware, cancellable game-time timed operation. |

### 3.3 Compilation, includes and analysis

- Scripts are top-level C# statements compiled into an in-memory assembly with a generated async entry point exposing `nb` (`IScriptApi`) and `args` (`string[]`) to the script body; `nb.Args` exposes the same launch arguments. Type declarations after top-level statements remain supported and line mappings point at the player's files.
- Compilation references only framework assemblies and `NullByte.ScriptApi`; it must not expose `NullByte.Core`, `NullByte.Scripting`, `NullByte.Presentation` or other game assemblies as metadata references to player code.
- Compilation, include resolution and analysis run off the game-owner loop. Source and included files are obtained as immutable snapshots through Core file queries; the compiler performs no host file I/O.
- `#include "path"` directives resolve against the host server's root-relative virtual paths. Includes are recursive, include each file once, allow at most eight levels of nesting, reject cycles, invalid paths and malformed directives, and accept only usings and type declarations in included files (`NB1006`). Legacy diagnostic IDs and mapped locations are preserved: `NB1001` missing include, `NB1002` cycle, `NB1003` nesting limit, `NB1004` invalid path, `NB1005` malformed directive, `NB1006` executable include content, `NB1007` forbidden API, `NB1008` blocking wait, `NB1009` non-yielding infinite loop, `NB1010` invalid RAM metadata.
- Restore the security analyzer bans on host I/O/network/reflection/interop/loading/game internals, host process/debugger/environment/thread/timer/parallel APIs, `Object.GetType`, reflection members, `Task.Run`/`ContinueWith`, and blocking waits (`Task.Wait`/`Result`, monitor/semaphore/event/barrier waits). Restore `NB1009` for unbounded loops that contain no cancellable `NullByte.ScriptApi` await. Analyzers are guardrails, not a hardened sandbox.
- Diagnostics are structured with ID, message, `Warning`/`Error` severity, 1-based line/column, optional file path, and 1-based end line/column. Compilation/analyzer errors prevent execution; warnings do not prevent execution and are reported alongside successful starts. `#line` mapping keeps diagnostics against the player's file paths and lines.
- Compilation caching is content-addressed over the root source and every resolved include's path/content (and compiler settings), reuses cached compilations across launches, shares simultaneous compilations of the same inputs, and never serves a stale result after a source/include edit.
- Compiled assemblies load in a collectible `AssemblyLoadContext` that shares only `NullByte.ScriptApi` from the host; each process unloads its context after execution.

### 3.4 Script processes, RAM, output and cancellation

- A script process has a monotonically allocated session-local PID, host server, normalized filename, arguments, thread count, total reserved RAM (`static per-thread RAM cost × threads`), state (`Running`, `Completed`, `Failed`, `Killed`), storage identity/values, and ancestor PIDs of launching script processes. Ancestors are kept even after they finish.
- **Launch handshake:**
  1. The launch request resolves host server/root access, reads the script file and includes through queries, compiles and measures per-thread RAM off-loop.
  2. A Core start command validates capability, host existence/discovery, root access, file existence, arguments, thread count, finite non-negative RAM and available host RAM (`server.RamGb - used RAM`), then allocates the PID, reserves RAM, creates the process record and emits `ScriptStarted` before code runs. The start rejection codes are `unlock-required`, `server-not-found`, `server-not-discovered`, `root-access-required`, `file-not-found`, `invalid-arguments`, `invalid-threads`, `invalid-ram-cost` and `script-ram-exceeded`.
  3. Runtime execution starts after the start command returns, using `Actor.Script("process-<pid>")` and the process cancellation token. The first-script milestone/capability effects from `ScriptStarted` are therefore in effect before the script's first API call.
- A script launch requires `scripts.execute`; scripts launched by scripts also require the launch capability and resolve files against the target host. Host root access is required. A rejected/failed start creates no process and reserves no RAM.
- **RAM:** used RAM on a server is the sum of active process reservations on that server, including killed processes until their execution has unwound and released its reservation. `mem` reports static per-thread cost × requested threads. `free` reports total, used and available RAM for the current server.
- **Kill/cancellation:** killing a running process through terminal `kill`/`killall` or `nb.Process.Kill`/`KillAll` immediately changes it to `Killed` so it is no longer listed by `ps` and cannot be killed again, emits a kill-requested event for the runtime, and keeps its RAM reserved until execution cleanup completes. The runtime cancels the process token, cancels operations owned by that script actor via `CancelOwnedOperationsCommand`, waits for cleanup, then tells Core to release the reservation/remove the active record. Normal completion/failure runs the same owned-operation cancellation cleanup before releasing RAM. Killed processes fire neither completion nor failure output.
- **Output and failure reporting:** `Print` delivers terminal output entries for that process; terminal start notices identify path and PID; compilation diagnostics are printed with file/line/column/ID/message; runtime startup/failure errors are printed with the process identity; cancellation prints a system notice. Output publication preserves per-process order for calls made sequentially from one execution flow, and no output listener failure may fault or kill a script. No per-process log store is added in this spec.
- **Prestige:** installing augmentations ends all running scripts and clears script process state; the runtime cancels all local executions when prestige occurs. No scripts restart after prestige.
- **Ephemeral source runs:** the runtime keeps an internal/test source-run path for compiling and executing supplied source without a VFS file (used by tests/tooling). It uses throwaway storage, performs no process persistence or RAM reservation, still checks capability/gates for API calls, emits the existing `ScriptStarted` event with the supplied hostname/filename, `threads = 1`, `ramCost = 0`, and reports failures through its result. File-backed launched processes use the full Core process lifecycle.

### 3.5 Terminal commands

All commands are registered in `TerminalCommandCatalog`, hidden from help and completion when their capability is locked, and reject locked invocations as unknown consistent with existing terminal behavior.

| Command | Capability | Behavior |
|---|---|---|
| `run <filename> [-t <threads>] [args...]` | `scripts.execute` | Resolve the normalized path relative to the player's current directory on the current server; `-t` is accepted only immediately after the filename and requires a positive integer; remaining tokens are script args. Starts a file-backed process; prints `Running <path> (PID <pid>).` on success, or the failure/diagnostics on error. Script output and failures appear asynchronously. File completion is offered for the filename. |
| `mem <filename> [-t <threads>]` | `scripts.inspect` | Measure static per-thread RAM from the current server file (including includes) without launching; print the required total RAM for the thread count or the compilation diagnostics/failure. |
| `free` | `scripts.inspect` | Print total, used and available RAM for the current server, with used percentage. |
| `ps` | `scripts.inspect` | List running processes on the current server with filename, PID, threads, state and args, or report none running. |
| `kill <pid>` | `scripts.control` | Validate a non-negative integer PID and request termination; print the kill outcome (`true`/`false` as in the old command). |
| `killall` | `scripts.control` | Request termination of every running script across the session and print how many were killed. |

### 3.6 Persistence and session lifecycle

- `GameSnapshot.CurrentVersion` bumps from `14` to `15`; versions `14` and earlier remain rejected with no migration or compatibility shim.
- Add a required `Scripts` snapshot section holding persisted launch records of running processes that are not descendants of another running process (the old persistable-process rule): host `ServerId`, normalized filename, arguments, threads, storage identity and persisted `Storage` values. PIDs, states, RAM reservations, ancestor PIDs of top-level records, locals, pending operations and logs are never saved. Completed, failed and killed processes are not saved.
- Restore validates the script section without emitting events: section/arrays present, valid host server IDs referring to restored authored/cloud servers, valid normalized filename, non-null arguments without null entries, threads ≥ 1, valid non-empty storage IDs without duplicates (or valid empty values normalized per storage rules), and valid persisted storage values (known tagged kinds, non-null keys, finite reals, bounded depth). Invalid script snapshots are rejected like other snapshot validation failures.
- On restore, persisted launch records become pending restarts rather than live processes. After startup restore or load-and-replace, the presentation/runtime claims the pending records and attempts to start each one once against the active session from the top: it recompiles the current file, revalidates host/root/file/RAM, allocates a new PID, restores the saved storage identity/values, and runs normally (including emitting `ScriptStarted`). Failures (missing host/file, no root, compile error, insufficient RAM) skip that record and report a restart-attempt notice without blocking other records or the load.
- Manual save captures the current running processes without stopping them. Manual load cancels/awaits all current scripts before swapping sessions, then restarts the new snapshot's persisted processes. Autosave uses the same snapshot section; startup restore offers the same restart path. New game cancels scripts and starts with no script state. Prestige clears all script state and pending restarts.
- Script storage values persist with their process launch record using an immutable tagged value hierarchy in Core and strict JSON serialization in Presentation (round-trip null, bool, int32, int64, real, text, list, map; reject unknown/malformed persisted values).

## 4. Architecture and ownership

### 4.1 Project responsibilities

| Project | Responsibility |
|---|---|
| `NullByte.ScriptApi` | Dependency-free full script contracts, DTOs, `ScriptApiException`, `RamCostAttribute`; references no game project. |
| `NullByte.Core` | Authoritative script process state, RAM reservations, storage, pending restarts, persistence section, script commands/queries/events, capability gates; gameplay command/query extensions needed by scripts (host targeting, file targeting, sleep, one-shot crime and activity status counters). |
| `NullByte.Scripting` | Roslyn compilation/includes/analyzers/cache, collectible assembly execution, script runtime/process handles, `ScriptApi` adapters, runtime result/notification contracts. References `Core` and `ScriptApi` only; never mutates Core state directly. |
| `NullByte.Presentation` | Terminal script commands and completion, notification wiring, composition root, save/new-game/load/get-session lifecycle hooks, persisted storage JSON converter, starter script content. |

### 4.2 Core state, messages and gates

- Add `GameState.Scripts` (`ScriptState` in `Gameplay/Scripting`) storing active process records (`Pid`, host `ServerId`, filename, args, threads, total RAM cost, state, ancestor PIDs, storage ID, storage dictionary), PID counter and restored pending-restart records. `GameState` restore validates and loads pending restarts; `RunReset`/prestige clears all script state.
- Core owns these typed contracts (names illustrative but the shapes and ownership are normative):
  - start/complete/kill/kill-all process commands with the validation order and codes above;
  - storage set/remove/clear commands and storage read query scoped to the owning active process actor;
  - queries for running processes on a host/server, per-server used RAM, and claiming/reading pending restarts;
  - a kill-requested event carrying the affected PID(s) so the runtime can cancel execution without Core calling into `Scripting`;
  - `ScriptStarted` gains the process PID while retaining its existing template fields (`hostname`, `filename`, `threads`, `ramCost` total reservation).
- Script process queries are read-only; Core projections/queries expose used RAM and active processes to terminal/runtime without a new Enhanced page. All validation happens before mutation; there is no rollback after partial mutation; handlers perform no I/O and never block or call `IGame`.
- Keep `RecordScriptStartedCommand` available for ephemeral source runs and map it to the same `ScriptStarted` event; file-backed launches use the process start command which emits `ScriptStarted` once.
- Add capability-gate mappings for all new script commands (`scripts.execute`, `scripts.inspect`, `scripts.control`) and targeted gameplay/file commands. `Actor.System` remains ungated for restart/internal operations.
- **Targeted gameplay extensions:**
  - add optional target server identity/hostname to hack, grow, weaken, backdoor, nuke and open-port commands; null means the player's current server (preserving terminal/UI behavior); non-null must resolve to a discovered server and uses that server's state/security/root/ports/requirements while resolving player money/skills normally;
  - add targeted server file operations/queries (recursive list, read, write with parent creation, delete, move, cross-server copy) with path validation, capability checks, standard file mutation events and no discovery/read events as specified;
  - add `Sleep` as a timed operation owned by the submitting script actor, participating in the existing fixed-step advance, pause/speed rules, cancellation and owned-operation cleanup;
  - extend `StartCrimeCommand` with a repeat flag (default true for existing terminal/UI behavior; script single-attempt uses false and stops with `ActivityStopReason.Completed` after the first `CrimeCompleted`), and add attempt/success counters to activity state/projection/snapshot validation so script status reports them;
  - extend server detail/query results with `ServerId` and used RAM as needed by adapters and terminal commands without changing existing display fields.

### 4.3 Scripting runtime and adapters

- `Scripting` owns a `ScriptRuntime` service (replacing the current one-shot `ScriptHost`/`ScriptRunner` responsibilities for file-backed processes) that:
  - resolves host/file includes through `IGame` queries, compiles/measures off-loop, and sends Core start commands;
  - keeps the local map from PID to `CancellationTokenSource`, execution task, actor and output sink; subscribes to Core kill-requested and prestige events to cancel matching local executions; never blocks the game loop;
  - cancels owned operations on cleanup before sending the Core completion command that releases RAM;
  - provides `RunSourceAsync` for the ephemeral test/tooling path, `MeasureRamAsync`, process queries/kill passthroughs, and restart/suspend hooks used by Presentation;
  - exposes process notifications (started/output/failed/canceled/restart-attempted) through an Rx observable suitable for terminal wiring.
- `ScriptApiAdapter` and sub-API adapters implement the restored interfaces over `IGame` commands/queries and `ScriptRuntime` process operations. They map `CommandResult` rejection codes/messages to `ScriptApiException`, map operation cancellation to `OperationCanceledException`, enforce adapter-only capability checks for queries/non-command calls, normalize/clone storage values, match names case-insensitively, and resolve hostnames using the process host/default rules.
- Script storage adapters issue Core commands/queries synchronously for `IDictionary` operations while executing on the script thread (never the game loop); value codec/normalization is shared with persistence conversion. Expected invalid keys/values throw `ScriptApiException` with the legacy codes.
- Operation waiting uses the existing `OperationWaiter` pattern. Crime waits subscribe to `CrimeCompleted`/`ActivityStopped` events after validating start (no wall-clock `Task.Delay` polling) and observe process cancellation.

### 4.4 Presentation wiring and content

- `App` creates the script runtime over `IGameSession`, passes it to terminal commands and `SaveCommands`/`NewGameService`, and disposes it with the window. Terminal `ScriptRunner` becomes the thin notification bridge that prefixes/forwards runtime output and diagnostics to the terminal transcript.
- Manual load/new game call runtime suspend/cancel-and-await before `session.Replace`; load/startup restore invokes the pending-restart path on the new session; new game does not restart scripts; prestige cancellation is event-driven.
- `ScriptCommands` implements the six terminal commands and adds file/pid completion as appropriate. `SaveGameService`'s JSON options gain the strict persisted script value converter; snapshot serialization/deserialization round-trips the new section.
- Update the retained home starter script `scripts/hello.cs` in `Content/network.json` (and the deterministic content converter input if it reproduces that file) to use the restored structured API (`nb.Player`, `nb.Server`, etc.). No other authored content changes.

## 5. Implementation phases

### S1 — Script API contracts and compilation pipeline

- Expand `NullByte.ScriptApi` to the old structured interfaces, DTOs, exception and `RamCostAttribute`.
- Port the old compiler pipeline into `NullByte.Scripting`: include scanner/resolver, source generator with mappings, analyzers, diagnostics, RAM breakdown/cache, collectible loading; limit metadata references to framework + ScriptApi.
- Update/add compilation and analyzer tests.

### S2 — Core script state and gameplay surfaces

- Add Core `ScriptState`, process/storage/restart commands/queries/events, snapshot v15 section and validation, prestige/new-game reset, capability gates and persisted value hierarchy.
- Add targeted server/file commands and queries, sleep operation, single-attempt crime mode, activity attempt/success tracking and server identity/used RAM query support.
- Add Core tests for process/RAM/cancellation semantics, targeted gameplay, storage, snapshot validation/restore and gates.

### S3 — Scripting runtime, adapters and terminal commands

- Implement `ScriptRuntime` process lifecycle coordination, notifications, cancellation/owned-operation cleanup, source-run path and restart hooks.
- Implement the full adapter surface over Core commands/queries/runtime.
- Implement terminal `run`/`mem`/`free`/`ps`/`kill`/`killall`, completion, session/prestige wiring and starter script update.
- Add Scripting and Presentation integration tests with fake time, including tutorial first-script behavior and all sub-APIs.

### S4 — Persistence, restart lifecycle and verification

- Wire save/load/autosave/new-game/startup restart lifecycle through `ScriptRuntime`, strict snapshot JSON conversion, restore failures and notices.
- Add end-to-end persistence/restart tests, update all affected existing tests, run solution build/format/tests.
- Update owning documentation.

## 6. Acceptance criteria

- [x] `IScriptApi` exposes the restored structured surface, `[RamCost]` metadata and old DTOs; scripts using `nb.Player`, `nb.Server`, `nb.Files`, `nb.Network`, `nb.Activities`, `nb.Factions`, `nb.Augmentations`, `nb.Botnet`, `nb.Cloud`, `nb.Process`, `nb.Storage`, `Print` and `SleepAsync` compile and run; the minimal root methods are gone and `hello.cs` uses the new surface.
- [x] `run <path> [-t n] [args...]` launches a file-backed process with PID, arguments and thread minimum; `ScriptStarted` is emitted before script code executes and the first-script milestone unlocks APIs before the first call.
- [x] Host resolution defaults to the process host, explicit unknown/undiscovered hosts throw `server-not-found`, and target-host actions/info never require changing the player's current server/directory.
- [x] Static RAM cost equals base 1.6 GB plus distinct used API member costs × threads; launch reserves total RAM, rejects over-capacity with `script-ram-exceeded`, releases RAM only after termination cleanup, and `mem`/`free`/`GetServerUsedRamAsync` report it correctly.
- [x] `ps` lists running processes on the current server; `kill`/`killall` stop processes once, cancel their owned operations, release RAM after cleanup and produce no completion/failure notice for killed processes.
- [x] Includes resolve recursively with legacy diagnostics `NB1001`–`NB1010`; compile errors block execution with mapped file/line/column diagnostics; warnings do not block; cache reuses unchanged graphs and invalidates on root/include edits.
- [x] Security analyzer rejects forbidden namespaces/APIs/blocking waits and non-yielding infinite loops; player code cannot reference non-ScriptApi game assemblies.
- [x] All sub-API methods implement their documented success/failure/exception/result semantics, capability codes (`unlock-required`), case-insensitive name matching, host targeting and background-only activity behavior; `CrimeAsync` completes one attempt through game time and reports outcome without wall-clock polling.
- [x] `nb.Storage` normalizes/clones allowed values, rejects invalid keys/values/cycles/depth with the legacy codes, is process-local, and is discarded when the process ends.
- [x] Snapshot version is `15`; running persistable processes and storage round-trip, invalid script snapshots are rejected, restore emits no events, and load/startup restart starts each saved process once from the top with a new PID and restored storage or reports a skipped failure.
- [x] Manual save leaves scripts running; manual load/cancel/new-game cancel current scripts before replacement; new game has no scripts; prestige ends all scripts and clears script state; startup restore restarts persisted processes.
- [x] `run`, `mem`, `free`, `ps`, `kill` and `killall` have the specified syntax, output, completion and capability visibility/gating; locked commands are hidden from help/completion and rejected as unknown.
- [x] Existing terminal, tutorial-flow, persistence, content and scripting tests pass after updating expectations for the restored API and snapshot version.

## 7. Verification and documentation

- Add/extend tests in `NullByte.Core.Tests` (script state/RAM/storage/snapshot/targeted commands/sleep/activity crime), `NullByte.Scripting.Tests` (compiler/includes/analyzers/RAM/cache/runtime/adapters/cancellation/restart) and `NullByte.Presentation.Tests` (terminal commands/notifications/capability gating/save-load-new-game-prestige wiring/starter script).
- Use deterministic fake clocks and event-based synchronization; no wall-clock sleeps or UI launches.
- Run from the repository root:
  - `dotnet restore NullByte.slnx`
  - `dotnet build NullByte.slnx`
  - `dotnet test NullByte.slnx`
  - `dotnet format NullByte.slnx --verify-no-changes --severity warn`
- Update the owning living docs: `Docs/ARCHITECTURE.md` (scripting ownership, process/RAM/storage, save section/version 15, capability gates, terminal commands), `Docs/GAMEPLAY.md` (script API/process/restart behavior, terminal commands), `Docs/DEVELOPMENT.md` (snapshot version), and `Docs/WPF.md` (terminal script commands and session lifecycle). Do not add history entries or edit generated wiki output.

## 8. Open questions and risks

- No blocking open questions: runtime parity is the agreed scope, the old structured `ScriptApi` replaces the current minimal methods, Core owns gameplay-visible process/RAM/storage state, and language-service/editor, output-log and queue work stay follow-ups.
- Risks to watch in implementation:
  - Core storage commands add one mailbox round trip per `nb.Storage` operation; tests should confirm responsiveness for ordinary script loops, and batching/local caching must not weaken persistence or ownership.
  - Cancellation cleanup ordering (cancel token → cancel owned operations → complete Core process → release RAM) must remain deterministic under fake time and concurrent kills.
  - Load/restart orchestration crosses presentation session replacement; tests must pin that no old-session process survives and no restart emits before the new session is active.
  - Replacing the current minimal `ScriptApi` breaks existing test scripts and `hello.cs`; update them in the same change rather than adding compatibility aliases.

## 9. Implementation tasks (tracking)

Tasks are ordered for integration; check a task when its acceptance criteria and verification are complete. `T1`/`T2`/`T3` may proceed in parallel where their owned files do not overlap. Shared contracts (`ScriptApi` interfaces, Core script messages/events, snapshot shapes) must be agreed before dependent tasks merge.

### T1 — Core targeted gameplay and activity prerequisites

- [x] **Complete**
- **Outcome:** Core can execute script-originated operations against explicit servers and support script waiting and single-attempt crime behavior without changing existing terminal/UI defaults.
- **Scope:**
  - Optional target server on hack/grow/weaken/backdoor/nuke/open-port commands with null preserving current-server behavior and existing validation/capability gates/events;
  - targeted server file commands/queries for recursive list, read, write with parent creation, delete, move and cross-server copy, including root-relative path validation, capability gates, mutation events and no discovery/read events;
  - `SleepCommand`/`SleepCompleted` timed operation type integrated with fixed-step advancement, cancellation and owned-operation cleanup;
  - `StartCrimeCommand` repeat flag (default true; false stops with `ActivityStopReason.Completed` after one completion) and attempt/success counters in activity state, view and snapshot validation;
  - server detail/query result additions needed by scripts (`ServerId`; used-RAM hook where not already owned by T2).
- **Exclusions:** Script runtime, ScriptApi adapters, terminal commands, snapshot version bump.
- **Dependencies:** None.
- **Ownership:** `NullByte.Core/Gameplay/{Operations,Network,Files,Activities}`, `NullByte.Core.Tests`.
- **Acceptance criteria:** Targeted commands act on the named server without moving the player; invalid/undiscovered/non-root targets reject with stable codes; existing terminal behavior is unchanged; sleep pauses/resumes/cancels with game time; single-attempt crime stops after one completion and counters update; targeted file operations create parents and emit the documented events.
- **Verification:** Focused `NullByte.Core.Tests` for targeted gameplay/files, sleep progression/cancellation, crime once/repeat, activity counters and gates; existing Core tests.
- **Documentation:** Update relevant `Docs/GAMEPLAY.md` / `Docs/ARCHITECTURE.md` behavior notes if user-visible Core behavior is described there.

### T2 — Core script state, RAM, storage and process contracts

- [x] **Complete**
- **Outcome:** Core is the authoritative owner of script processes, PIDs, RAM reservations, process-local storage and pending restarts, exposed through typed messages without runtime/execution coupling.
- **Scope:**
  - `GameState.Scripts` (`ScriptState`) with process records, PID allocation, reservations, storage, pending-restart storage and `GameContext` access;
  - process start/complete/kill/kill-all commands, storage set/remove/clear commands, process/used-RAM/storage/pending-restart queries and kill-requested event;
  - `ScriptStarted` PID extension plus preserved `RecordScriptStartedCommand` path for ephemeral source runs;
  - `PersistedScriptValue` hierarchy/value validation and storage ownership/actor checks;
  - capability-gate entries for script commands (`scripts.execute`/`scripts.inspect`/`scripts.control`), prestige/reset clearing;
  - in-memory pending-restart records and claim command/query (snapshot serialization deferred to T6).
- **Exclusions:** Snapshot version/shape changes and JSON conversion (T6); runtime execution and ScriptApi adapters (T4); terminal commands (T5).
- **Dependencies:** None (coordinate with T1 on shared Core gameplay files).
- **Ownership:** `NullByte.Core/Gameplay/Scripting`, `NullByte.Core/Runtime`, `NullByte.Core.Tests`.
- **Acceptance criteria:** Start validation order/codes and RAM reservation match the spec; over-capacity starts reject without a PID/reservation; kill marks a process killed once, holds RAM until completion and releases it on completion; completion cleans active state; storage rejects invalid values/keys and enforces process ownership; prestige clears script state; `GameView`/queries remain immutable and no handler performs I/O or blocks.
- **Verification:** Focused `NullByte.Core.Tests` for start/RAM limits/concurrent reservations, kill/complete races, storage normalization/ownership, capability gates, prestige/reset and pending-restart handshake.
- **Documentation:** Add/refresh scripting state/contracts notes in `Docs/ARCHITECTURE.md`.

### T3 — ScriptApi contracts and compilation pipeline

- [x] **Complete**
- **Outcome:** The restored script-facing contract and compiler pipeline compile player scripts with includes, analyzers, diagnostics, RAM costing and caching.
- **Scope:**
  - Replace current `NullByte.ScriptApi` surface with the full old structured interfaces, DTOs, `ScriptApiException` and `[RamCost]` metadata;
  - port compiler source generator/mapped diagnostics, `#include` scanner/resolver (`NB1001`–`NB1006`), security/blocking/cooperative-loop analyzers (`NB1007`–`NB1009`), RAM analyzer/breakdown (`NB1010`) and content-addressed cache;
  - restrict metadata references to framework + ScriptApi and keep execution in a collectible load context;
  - update existing Scripting/Presentation call sites/tests needed to compile against the restored contracts; full behavior is completed in T4.
- **Exclusions:** Runtime process orchestration, full adapter behavior, terminal commands, persistence.
- **Dependencies:** None (ScriptApi/Compilation are independent; T4 requires this contract).
- **Ownership:** `NullByte.ScriptApi`, `NullByte.Scripting/Compilation`, `NullByte.Scripting.Tests`.
- **Acceptance criteria:** All restored API/DTO types and RAM costs match the spec; top-level script + `args`/`nb` generation works; includes obey depth/cycle/duplicate/library rules and diagnostics map to player files; analyzers reject forbidden APIs/blocking waits/non-yielding loops; cache shares identical compilations and invalidates on root/include edits; game assemblies are not exposed to player code.
- **Verification:** `NullByte.Scripting.Tests` compilation, include, analyzer, RAM, cache and diagnostic mapping tests; solution build.
- **Documentation:** Capture compilation/analyzer rules in the scripting section of `Docs/ARCHITECTURE.md`.

### T4 — Script runtime lifecycle and full ScriptApi adapters

- [x] **Complete**
- **Outcome:** File-backed scripts run through Core process state with full old `ScriptApi` behavior, cancellation, storage, process commands and runtime notifications.
- **Scope:**
  - `ScriptRuntime` process handle map (PID → token/execution/actor/output), compilation/measurement off-loop, Core start/complete handshake, kill-requested and prestige event subscriptions, owned-operation cancellation cleanup and RAM release;
  - ephemeral source-run path with throwaway storage and existing `ScriptStarted` behavior;
  - all sub-API adapters (`Player`, `Files`, `Botnet`, `Cloud`, `Activities`, `Factions`, `Augmentations`, `Server`, `Network`, `Process`, `Storage`, `Print`, `SleepAsync`) mapping to Core commands/queries/runtime, including capability/error mapping, hostname/name matching, thread minimum, storage codec and game-time waits (operation/event based, no `Task.Delay` polling);
  - script notification contract for Presentation.
- **Exclusions:** Terminal commands/composition (T5), snapshot persistence/restart orchestration (T6).
- **Dependencies:** T1, T2, T3.
- **Ownership:** `NullByte.Scripting/Runtime`, `NullByte.Scripting/Adapters`, `NullByte.Scripting.Tests`, `NullByte.Core` contract fixes only where needed.
- **Acceptance criteria:** Every ScriptApi surface behaves per §3 with the documented capability/result/exception semantics; process starts emit `ScriptStarted` before code; first-script tutorial unlocks work before first call; kill/failure cancels owned operations and releases RAM; storage is process-local and normalized; `Process` APIs work for children/exec/ps/kill/ram; `CrimeAsync` completes once through game time; adapters never mutate Core state off-loop.
- **Verification:** `NullByte.Scripting.Tests` end-to-end tests against real runtimes and fake time for all API surfaces, process lifecycle/RAM/kill/cleanup, storage, includes, tutorial first-script, capability gating and ephemeral source runs.
- **Documentation:** Update `Docs/ARCHITECTURE.md` scripting runtime/ownership and `Docs/GAMEPLAY.md` script API behavior.

### T5 — Terminal script commands and presentation wiring

- [x] **Complete**
- **Outcome:** Players can run and manage file-backed scripts from the terminal, with correct output, diagnostics, completion and lifecycle cancellation.
- **Scope:**
  - `run` (args, `-t`), `mem`, `free`, `ps`, `kill`, `killall` descriptors, parsing, output, completion, capability visibility and rejection behavior;
  - `ScriptRunner` notification bridge and process output/diagnostic forwarding;
  - `App` composition using `ScriptRuntime` over the session; existing load/new-game hooks suspend/cancel scripts before replacement;
  - update retained `scripts/hello.cs` in `Content/network.json` and its deterministic converter input to the restored structured API.
- **Exclusions:** Persisted process restart (T6), editor/language service, output logs/queues, new UI pages.
- **Dependencies:** T4.
- **Ownership:** `NullByte.Presentation/Terminal`, `NullByte.Presentation/App.xaml.cs`, `Content/network.json`, `Scripts/convert-legacy-content.ps1` if needed, `NullByte.Presentation.Tests`.
- **Acceptance criteria:** All six commands match §3.5 and are hidden/rejected when locked; run supports arguments and threads with path resolution; output/diagnostics reach the terminal with process identity and preserve ordering/isolation; mem/free/ps/kill/killall reflect Core state; session/new-game cancellation awaits unwinding; starter script compiles and runs with the new API.
- **Verification:** `NullByte.Presentation.Tests` terminal command, completion, gating, notification, session cancellation and starter-script tests.
- **Documentation:** Update `Docs/WPF.md` and terminal/script sections of `Docs/GAMEPLAY.md`.

### T6 — Persistence, snapshot version 15 and restart lifecycle

- [x] **Complete**
- **Outcome:** Running scripts and their storage survive save/load and startup restore, with strict snapshot validation and correct lifecycle cleanup everywhere else.
- **Scope:**
  - `GameSnapshot` version 15 `Scripts` section with persistable-process capture and full snapshot validation;
  - restore into pending restarts, claim/restart attempts with new PIDs, restored storage identity/values, success/failure notices;
  - strict JSON converter for persisted storage values in `SaveGameService`; update save snapshots/version expectations in tests;
  - presentation orchestration for manual load, autosave startup restore, new game and prestige (no restart for new game/prestige; cancel/await old session before replace; restart after new session is active);
  - verify save leaves scripts running and failed restart records are skipped without blocking load.
- **Exclusions:** Persisting execution state, logs, queues, old save migration.
- **Dependencies:** T2, T4, T5.
- **Ownership:** `NullByte.Core/Persistence`, `NullByte.Core/Gameplay/Scripting`, `NullByte.Scripting` runtime restart hooks, `NullByte.Presentation/Persistence`, `NullByte.Presentation/Terminal`, all three test projects as applicable.
- **Acceptance criteria:** Running persistable processes + storage round-trip exactly at version 15; invalid script snapshots reject; restore emits no events; load/startup restarts each persistable process once with new PID/restored storage; child-of-running processes are not duplicated; missing host/file/root/compile/RAM failures skip with notice; manual save keeps processes alive; load/new-game cancel old scripts before replacement; prestige clears scripts; version 14 saves reject.
- **Verification:** Core snapshot capture/validation/restore tests, Scripting restart tests with fake time, Presentation save/load/autosave/new-game/prestige integration tests, existing persistence tests updated to v15.
- **Documentation:** Update `Docs/ARCHITECTURE.md` (snapshot section/version), `Docs/GAMEPLAY.md` (script persistence/restart), `Docs/DEVELOPMENT.md` (version 15), `Docs/WPF.md` (load/startup lifecycle).

### T7 — Full verification and living documentation pass

- [x] **Complete**
- **Outcome:** The implemented feature satisfies the whole specification with consistent living documentation and no stale references to the removed minimal scripting slice.
- **Scope:**
  - Run the acceptance-criteria sweep from §6 and full solution restore/build/test/format checks;
  - remove obsolete current-slice API/terminal documentation and tests, confirm no compatibility aliases remain;
  - finalize owning docs (`ARCHITECTURE`, `GAMEPLAY`, `DEVELOPMENT`, `WPF`) and confirm solver/spec tracking is complete.
- **Exclusions:** Follow-up editor/language service, output logs and queues.
- **Dependencies:** T1–T6.
- **Ownership:** Whole solution; docs owners.
- **Acceptance criteria:** Every §6 checklist item is verified; full solution test suite and format verification pass; docs describe implemented behavior without stale minimal-API statements; no unrelated changes or generated wiki edits.
- **Verification:** `dotnet restore NullByte.slnx`, `dotnet build NullByte.slnx`, `dotnet test NullByte.slnx`, `dotnet format NullByte.slnx --verify-no-changes --severity warn`.
- **Documentation:** Final consistency pass across the four owning docs and this spec's task checkboxes.

### Integration notes

- **Shared contracts:** `ScriptApi` types (T3) are consumed by all adapters (T4); Core script messages/events and snapshot records (T2/T6) are consumed by runtime, adapters, terminal and persistence. Land contract changes before parallel dependents integrate.
- **Possible parallel work:** T1 and T2 are separate Core feature areas; T3 is independent in `ScriptApi`/`Compilation`; avoid concurrent edits to `GameSnapshot`, `GameState`, `CapabilityGate`, `GameFeatureRegistration`, or `TerminalCommandCatalog`.
- **Integration order:** T1 + T2 + T3 → T4 → T5 → T6 → T7. If implementation reveals a gap in the specification, update this spec first rather than expanding a task silently.
