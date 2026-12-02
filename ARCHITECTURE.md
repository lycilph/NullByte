# NullByte Architecture

## Purpose

NullByte is layered around a shared Core game model and services. UI, scripts and external tools are adapters over that shared gameplay implementation.

This file is the canonical home for architectural rules. `DECISIONS.md` records why they exist, `CODEBASE.md` says where things live, and `DEVELOPMENT.md` describes the workflow.

## Dependency direction

The intended direction is broadly:

```text
ConsoleUI ─┐
Editor ────┼──> Shell / Scripting ──> Core
VS Code ───┘

Core
├── Domain
├── Services
├── Simulation / Systems
├── Time / Threading
├── Persistence models
└── Script API contracts
```

The exact project references are the source of truth; this diagram describes responsibility rather than every assembly reference.

## Game-thread ownership

Mutable game state has one owner: the game thread.

External callers — console commands, editor requests and script execution — must cross into the game-thread boundary before reading or changing mutable gameplay state.

This avoids pervasive locking and makes simulation ordering explicit.

**Rule:** do not add locks around Core state to solve a problem that is actually a game-thread ownership problem.

## Runtime composition

The runtime is composed roughly as:

```text
GameHost
  └── GameSession
       ├── GameState
       ├── Core services
       ├── Simulation systems
       ├── ScriptService
       └── Persistence services

Console commands ───────────────┘
External editor ────────────────┘
Scripts ────────────────────────┘
```

`GameHost` owns replacement of the current session. The session owns the live game state and its services.

The WPF `NullByte` project is currently a minimal standalone shell and is not part of the playable runtime composition.

## Core services and systems

Services implement operations over game state; systems advance recurring simulation.

Examples:

- `ServerActions` — server/gameplay actions.
- `NetworkService` — network behavior.
- `ActivityService` — activity lifecycle and attempts.
- `BotnetService` — botnet behavior.
- `ActivitySystem` — activity progression.
- `BotnetSystem` — botnet progression.

The distinction is useful when deciding where new behavior belongs: a user/request-driven operation generally belongs in a service; recurring time-driven progression belongs in a system.

## Time and scheduling

Game time is abstracted through `IGameClock` and scheduling through `GameScheduler`.

Long-running gameplay must not block the game thread with `Thread.Sleep`, `.Wait()`, `.Result`, or equivalent synchronous waits.

Use game-time scheduling so that:

- simulation remains responsive;
- tests can use `FakeGameClock`;
- long-running operations can suspend without tying up a thread.

Inject deterministic seams such as clocks and randomness where behavior needs reliable tests.

## Activities

Activities use a shared lifecycle for study/training, jobs and crimes.

An activity can run in:

- **Focused mode** — the console is blocked while the activity runs.
- **Background mode** — the console remains available, with a 20% reward penalty.

New long-running activities should normally reuse this lifecycle rather than inventing a separate scheduler or persistence mechanism.

## Virtual file system

The VFS is authoritative for player files and folders.

There are two important path contexts:

- Console commands can work with the current working directory.
- Scripts and editor operations use server-root-relative paths where appropriate.

Path handling should go through `VirtualPath` and `PathResolver` rather than ad-hoc string manipulation.

The VS Code extension exposes the same in-game folders/files through its virtual filesystem.

## Scripting architecture

The script pipeline is:

```text
source
  ↓
include resolution / SourceSnapshot
  ↓
generated script wrapper
  ↓
Roslyn compilation
  ↓
diagnostics + RAM analysis
  ↓
assembly
  ↓
ScriptRunner
  ↓
INullByteApi
  ↓
Core services
  ↓
GameState
```

`ScriptService` coordinates compilation, starting/restoring processes and RAM measurement. `ScriptProcessManager` tracks running processes.

The script API delegates gameplay behavior to Core services. It must not become a second implementation of the game's rules.

### Snapshot boundary

Roslyn/editor work should operate on immutable source snapshots rather than live mutable game state.

A running script keeps the compiled snapshot it started with. Editing a source file later affects future compilations, not the already-running process.

### Script sandbox and safety

Player scripts run as compiled .NET code inside the game process. The scripting layer applies practical safeguards at compilation and runtime, but it is not a hardened security boundary.

The safeguards live in `ScriptCompiler` (reference allow-list) and `ScriptSecurityAnalyzer` (semantic checks), plus failure handling in `ScriptRunner` and `ScriptService`:

- **Reference allow-list.** Scripts compile only against a short list of framework assemblies and the `NullByte.Core` assembly. The allow-list limits what can be named, but `System.Private.CoreLib` contains most of the dangerous types, so the analyzer below does the real work.
- **Banned APIs (`NB1007`).** Resolved symbols are matched against banned namespaces (file system, network, reflection, native interop, assembly loading), banned types (`Environment`, `Process`, `Thread`, `ThreadPool`, `Timer`, `Activator`, `AppDomain`, `GC`, `Unsafe` and similar) and banned members of otherwise harmless types (`Type.GetType`/`GetMethod`/`Assembly`..., `Delegate.CreateDelegate`/`DynamicInvoke`, `Task.Run`/`Factory`/`Start`/`ContinueWith`). The reflection and background-work bans close the obvious routes around the namespace bans and keep scripts from starting work that outlives their process.
- **Game internals (`NB1007`).** Scripts see the whole `NullByte.Core` assembly at compile time, so the analyzer also bans the internal namespaces (`Domain`, `Persistence`, `Simulation`, `Systems`, `Threading`, `Time`, `World`, `Formulas`, `Randomness`, `Configuration`) and the concrete API and service types behind `nb`. Scripts may use only the `INullByteApi` interfaces, their result types and `NullByte.Core.Scripting`. Update the list when new Core namespaces are added.
- **Blocking APIs (`NB1008`).** `Task.Wait`/`WaitAll`/`WaitAny`, `.Result`, `GetAwaiter().GetResult()`, wait handles, `Monitor.Wait`, `SpinWait.SpinUntil` and similar are rejected. Asynchronous waiting (`await`) is allowed.
- **Cooperative loops (`NB1009`).** A `while`, `do` or condition-less/constant-true `for` loop must contain a real yield point: an `await` that is not on an already-completed task (`Task.CompletedTask`, `Task.FromResult`...), an `await foreach` or an `await using`. `foreach` loops and `for` loops with a condition are accepted without one, because ordinary code uses them to walk finite ranges. Awaits inside nested lambdas and local functions do not count for the enclosing loop.
- **Failure containment.** A script exception is recorded on the process (state `Failed`), reserved RAM is released, the collectible load context is unloaded even if `LoadContextCreated` throws, and each `ProcessCompleted`/`ProcessFailed` observer is invoked in isolation. An observer that throws never changes the script's outcome or prevents other observers from running; the failure is written to `System.Diagnostics.Trace` so a host bug is not hidden.

Each banned usage is reported once, at its outermost expression, rather than once per nested name.

The intended threat model is accidental mistakes and common attempts to access the host environment in a hobby game. It does not attempt to contain a determined attacker.

Important limitations:

- The banned lists and the reference allow-list reduce exposure; they do not prove that every reachable API is safe. They are name-based, so a newly added framework or Core type is not covered until it is added to the lists.
- The loop check is syntactic. It does not prove that a loop terminates or that a yield point is reached on every path, and it does not see `goto`-based loops, unbounded `foreach` over an infinite enumerable, recursion or expensive but finite computations. `await Task.Delay(0)` and similar calls that complete immediately are not recognised as non-yielding.
- Script cancellation is cooperative and takes effect at asynchronous yield points. Arbitrary synchronous code cannot be safely interrupted by the current runtime.
- There is no memory limit and no stack limit: a script can exhaust memory, and unbounded recursion ends in a stack overflow that terminates the whole game process.
- There is no separate process boundary and no hard execution-time limit (see DECISIONS.md #14).

Treat these measures as guardrails for ordinary gameplay scripts, not as a substitute for operating-system-level isolation when running untrusted code.

## External editor architecture

The VS Code extension communicates with the game through a WebSocket/JSON protocol:

```text
VS Code
  ↓
NullByte.vscode client
  ↓ WebSocket / JSON
NullByte.Editor
  ↓ game-thread boundary
GameSession / VFS / ScriptService
```

Editor operations reuse the same Core/Scripting behavior as the console.

Editor-specific code should primarily translate protocol requests/responses and editor concerns. It should not contain separate gameplay rules.

`EditorServer` exposes a narrow `IExternalEditorStatus` to ConsoleUI instead of making the console depend on the full editor implementation.

## Console terminal

`ThreadSafeConsoleTerminal` follows the same ownership idea as the game thread, on a smaller scale: one UI loop owns all terminal state, and every other thread changes it only by posting a `TerminalRequest` to a channel.

```text
any thread ──> ThreadSafeConsoleTerminal ──(request channel)──> UI loop
                                                                  ├── TerminalState (OutputHistory, LineEditor, FullScreenController, ...)
                                                                  ├── TerminalRenderer ──> ITerminalConsole ──> System.Console
                                                                  └── command channel ──> GameHost
```

- A new kind of change is a new `TerminalRequest` record that knows how to apply itself, plus a method on the terminal that posts it.
- `TerminalState`, `LineEditor`, `OutputHistory` and `FullScreenController` have no console and no threads, so they are tested directly.
- Only `SystemConsole` touches `System.Console`. Tests use `FakeTerminalConsole` and call `ProcessFrame()` instead of running the loop.
- Manual `hack`, `grow`, `weaken` and `backdoor` commands run through the terminal's live-panel mechanism. Ctrl+C requests cooperative cancellation of the active action; it is distinct from stopping the terminal.
- Cancellation is checked by the Core `ServerActions` operation after its scheduled delay and before applying gameplay effects. A canceled manual action therefore stops without applying its action effects or rewards.
- The `edit` command opens the nano-style editor through `IGameTerminal.EditTextAsync`. The editor is a mode of the UI loop: while it is open it owns the keyboard (even global hotkeys do not apply) and the whole screen, and the command awaits the text it returns. The task is canceled if the terminal stops first.
- Do not add locks to the terminal state; add a request.

## Host lifecycle

The host owns session replacement.

Operations such as shutdown, load and reset are represented as host-level requests through `HostRequestMailbox`.

This avoids disposing/replacing the active session from inside the command currently executing against it.

When a session is replaced:

- old subscriptions must be detached;
- the new session becomes the sole active session;
- external-editor status is refreshed/notified as appropriate.

## Factions, augmentations and prestige

Factions invite the player when their conditions hold (`FactionService`, checked every few seconds by `FactionSystem`). Faction work is an `Activity` like the others, so it shares the focused/background lifecycle and earns reputation through `ActivitySystem`.

Augmentations are bought from factions and queued (`AugmentationService`). They do nothing until installed. Their effects are multipliers (`ModifierKind`) that `PlayerModifiers` collects once per session and `FormulaSet` hands to the formulas, so no caller applies them itself.

Scripts can read this state through the read-only `nb.Factions` and `nb.Augmentations` APIs (gated by `factions.inspect` and `augmentations.inspect`). Joining, working, donating, buying and installing stay in the console: installing ends every script, and the player should decide it.

Installing augmentations is the prestige. `PrestigeService` builds the next run's `GameState` from a fresh world plus what carries over: installed augmentations, favor (reputation turned into favor), owned programs, the narrative state and the home-server files. The `install` command builds that state on the game thread and asks the host to replace the session (`HostRequest.Install`); installed augmentations never change inside a running session. Factions and augmentations are data (`factions.json`, `augmentations.json`) validated by `ProgressionCatalogLoader`.

## Persistence

Persistence is deliberately separate from live runtime objects:

```text
GameState
  ↓
SaveGameMapper
  ↓
versioned SaveGame
  ↓
SaveGameSerializer
  ↓
SaveManager
  ↓
ISaveStore
```

Save files are versioned and upgraded through explicit migrations.

Live CLR execution state is reconstructed when loading rather than serialized as running objects.

Migrations live in `NullByte.Core/Persistence/Migrations/`; the highest-numbered migration there defines the current save version.

## Configuration

Configuration follows:

```text
defaults
  ↓
settings.json
  ↓
CLI overrides
  ↓
validation
  ↓
immutable runtime options
```

Keep parsing, validation and runtime configuration concerns separated.

## Testing architecture

Tests are split with the corresponding production layers:

- `NullByte.Core.Tests`
- `NullByte.Scripting.Tests`
- `NullByte.Shell.Tests`
- `NullByte.ConsoleUI.Tests`
- `NullByte.Editor.Tests`

Prefer testing behavior at the lowest layer that owns it. Use higher-level tests for integration boundaries rather than duplicating every lower-level test.

Deterministic clocks and other injected seams should be preferred over wall-clock sleeps.

## Extension patterns

When adding a feature:

1. Put persistent concepts in Core domain models.
2. Put gameplay operations in Core services/formulas.
3. Put recurring progression in simulation systems.
4. Expose functionality to scripts through the Core scripting API.
5. Adapt it to the console/editor rather than implementing a second rule set.
6. Add tests at the owning layer and integration tests at important boundaries.
7. Update documentation when the architecture or a significant decision changes.

## Architectural warning signs

Treat these as reasons to stop and reconsider:

- gameplay rules implemented in a console command;
- gameplay rules implemented only in the scripting API;
- editor-specific versions of Core operations;
- locks added around GameState;
- blocking waits on the game thread;
- real-time delays in deterministic tests;
- serialization of live process/thread objects;
- duplicate path parsing rules;
- a new long-running activity with its own lifecycle;
- background Roslyn work reading mutable GameState directly.

## Core principles

1. **One gameplay implementation.** Core owns the rules.
2. **One state owner.** The game thread owns mutable state.
3. **Game time is explicit.** Long-running behavior uses the scheduler/clock.
4. **Adapters stay thin.** Console, scripts and editor translate into Core.
5. **Snapshots cross background boundaries.**
6. **Persistence is explicit and versioned.**
7. **Prefer small, testable seams over global coordination.**


## Server identity and cloud servers

Servers have two distinct identities:

- **Server ID** is immutable and is used for internal relationships.
- **Hostname** is mutable and is the player-facing name used by commands and scripting.

Internal references such as network connections, script process hosts and filesystem ownership use server IDs. Hostname lookup remains an adapter-friendly interface for player-facing operations. Renaming therefore changes the public name without changing the server's identity or its existing state.

Cloud servers are ordinary `Server` instances marked with `IsCloudServer`. `CloudServerService` owns purchase, upgrade and rename operations, while `CloudServerFormulas` owns their configurable pricing and RAM-tier calculations. Console commands and the `nb.Cloud` scripting API delegate to this service rather than implementing cloud-server rules themselves.

Cloud servers start with 8 GB RAM, zero money, minimum security and root access, are immediately discoverable, and connect to the player's home server. Supported RAM tiers are 8, 16, 32, 64, 128 and 256 GB. The design deliberately leaves room for future infrastructure such as CPU cores without implementing them now.

## Player-owned programs

Programs are persistent player-owned capabilities acquired through the in-game dark web. The player stores stable program IDs; the Core program catalog owns definitions and the Core program service owns purchase rules. Program ownership is distinct from narrative progression: a command may require both its narrative capability and a purchased program. Program categories describe feature unlocks, server operations and monitoring, but do not imply dynamic loading or a plugin framework. Program-specific gameplay remains in the relevant Core service rather than in command handlers.

### Ports

Servers expose a fixed set of ports (`Server.Ports`, IDs from `PortCatalog`: `ssh`, `ftp`, `smtp`, `http`, `sql`) and need a number of them open (`Server.RequiredPorts`) before they can be nuked. Each port is opened by its own program, bought on the dark web like the network map. The programs are prerequisites, not executables: `ServerActions.OpenPort` checks ownership and opens the port, and `ServerActions.Nuke` checks hacking level and then open ports. Which ports are open is server state, saved with the server (save version 13) and reset by installing augmentations, while the programs carry over. Console (`openport`), scripts (`nb.OpenPort`) and `analyze` all go through these Core members.
