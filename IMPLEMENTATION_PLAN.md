# NullByte Implementation Plan

**Status:** M1–M7 and M9 are implemented; M8 is in progress on `feature/m8-facts-content`. Facts/content foundations, the audited terminal progression/capability sequence and M8.3 narrative events/discoveries/delivery are implemented; dialogue, journal/WPF integration, WPF/ScriptApi capability enforcement and remaining persistence/prestige hardening are pending. See `M8_SPECIFICATION.md` for the detailed slice status. Transactional rollback for partially mutating failed handlers remains a documented limitation.

This plan describes the fresh WPF game-runtime foundation. The previous console implementation on `Version0_8` remains a reference, not a dependency. The existing WPF shell, Domain model, Content model, ScriptApi boundary and Infrastructure persistence are retained where they fit the agreed architecture.

## 1. Goals and constraints

- WPF is the game host; the console is not a second runtime host.
- Rebuild the runtime deliberately rather than mechanically porting the old implementation.
- Keep mutable game state under one owner and expose immutable read models to consumers.
- Route all state-changing requests through one typed command pipeline.
- Make terminal, WPF, scripts and automated systems consumers of the same game API.
- Keep Domain synchronous and independent of threading, I/O, persistence and presentation.
- Preserve deterministic tests and explicit time semantics.
- Implement in small increments with tests and acceptance criteria.
- Keep documentation aligned with the actual repository; distinguish implemented foundations from planned runtime components.

## 2. Branch and review strategy

- `Version0_8` is the preserved release/reference baseline.
- `master` is the development line for the new WPF implementation.
- Use feature branches for discrete changes.
- Commit to feature branches when approved.
- **Never merge to `master` without explicit user approval.**
- Review architecture and acceptance criteria before substantial implementation.

## 3. Existing foundations to retain

The current solution already has useful foundations:
- WPF application shell, navigation, themes, startup sequence and terminal presentation.
- `NullByte.Core` terminal session/dispatcher and save snapshot/store contracts.
- `NullByte.Domain` GameState, Player, Network, Server, ServerId and initial simulation boundary.
- `NullByte.Content` authored network/progression definitions and validation.
- `NullByte.ScriptApi` narrow script-facing assembly boundary.
- `NullByte.Infrastructure` versioned save serialization/storage and authored-content loading/adaptation.
- Architecture and layer tests plus project-local test infrastructure conventions.

Do not reintroduce the old Core game-session/thread/scheduler design as a port. The new runtime API and processing model are designed around commands, snapshots, facts/events and the tick lifecycle in `ARCHITECTURE.md`.

## 4. Target project boundaries

| Project | Responsibility |
|---|---|
| `NullByte.Presentation` | WPF executable, presentation and composition root |
| `NullByte.Core` | IGame, command pipeline, mailbox, game loop, snapshots, event delivery and application use cases |
| `NullByte.Domain` | Mutable game state, entities, rules and deterministic domain operations |
| `NullByte.Content` | Authored definitions, schema and validation |
| `NullByte.ScriptApi` | Explicit public script contracts and DTOs |
| `NullByte.Scripting` | Roslyn compilation, script loading/execution and Core adapter |
| `NullByte.Infrastructure` | Persistence, filesystem/content loading and external integrations |

Core owns orchestration; Domain owns gameplay rules; Infrastructure implements Core ports. `NullByte.Scripting` depends on Core and ScriptApi, while compiled scripts reference ScriptApi only. Presentation composes the scripting host but does not expose Domain state. Presentation must not reference Domain directly.

## 5. Runtime contract and invariants

The public game boundary is `IGame : IAsyncDisposable` with:
- `SubmitAsync<T>(ICommand<T>, Actor, CancellationToken)`
- `Current`, the latest immutable GameDynamicView
- `Events`, an ordered observable stream of immutable GameEvent values

Core owns typed commands and queries, their handlers and results, actors, policy evaluation, shared mailbox processing, dynamic snapshots and event delivery. Handlers are synchronous and execute on the game thread. Expected gameplay rejections are values, not exceptions. Typed read-only queries share the bounded FIFO mailbox with commands and return immutable purpose-specific DTOs.

The game thread is the sole owner of mutable GameState. No mutable Domain entity crosses the Core boundary. Actor policy (capabilities, RAM cost, rate limits and actor-specific restrictions) is evaluated centrally on the game thread before handler execution; handlers do not branch on actor kind.

The tick order is fixed:
1. Drain a bounded FIFO command batch.
2. Advance timed operations and simulation systems.
3. Evaluate facts, milestones and narrative consequences.
4. Publish one immutable dynamic snapshot and ordered events, then complete callers whose mailbox work has completed. Durable save snapshots are captured only for explicit save requests at this boundary, never on every tick.

Commands submitted during a tick, including System-generated commands, are processed in the next batch. Event observers run asynchronously off the game thread. A successful command task completes after its resulting snapshot/event publication, but does not wait for subscriber callbacks to finish. New event subscribers receive no replay and use Current for initial state.

Timed gameplay actions remain pending until their world-managed operation completes, is rejected or is canceled. They are advanced by fixed simulation steps, not Task.Delay. Every operation records its initiating Actor as owner. Individual cancellation and owner-lifetime cancellation are processed by the game thread and race with completion there; exactly one terminal transition wins. A canceled operation produces no gameplay outcome or completion facts and releases operation-scoped reservations. A completed operation applies its outcome exactly once, including an unsuccessful hack attempt's defined completion effects. Stopping a script cancels all operations it owns; individually canceling an operation cancels only that await, so a still-running script can catch OperationCanceledException and continue. Script-lifetime cancellation remains terminal for the script. Manual operations share the same lifecycle, with Ctrl+C requesting cancellation of the active operation. The game clock has pause and speed-multiplier support; game time advances only with successfully processed fixed steps.

## 6. Milestones

Milestones are outcomes, not estimates. Each milestone is broken into small implementation steps before coding. M1–M10 are the new runtime sequence; previous milestone labels from earlier WPF work are historical and do not define this sequence.

### M1 — Game runtime contract and command pipeline
**Status: Complete**

- [x] Define Actor/ActorKind and stable actor identity conventions.
- [x] Define typed ICommand<TResult>, synchronous ICommandHandler<TCommand,TResult>, CommandContext and CommandResult<T>.
- [x] Define immutable GameDynamicView and GameEvent contracts.
- [x] Introduce IGame : IAsyncDisposable with SubmitAsync, Current and Events.
- [x] Add focused contract tests for actor identity, command-result semantics and immutable snapshot construction.
- [x] Implement a bounded FIFO mailbox and dedicated game-state owner thread.
- [x] Add a typed command-handler registry that is sealed when a Game instance is created.
- [x] Publish immutable snapshots atomically after each bounded command batch.
- [x] Stage command events and deliver them in order on a separate asynchronous worker.
- [x] Complete command tasks only after snapshot publication and event enqueueing.
- [x] Define cancellation at the acceptance boundary: cancellation before acceptance prevents enqueue; accepted commands execute to completion.
- [x] Drain accepted commands and event deliveries during asynchronous disposal.
- [x] Add tests for concurrent submissions, FIFO order, owner-thread affinity, cancellation, publication ordering and event delivery isolation.
- [x] Require an explicit actor policy when constructing a Game instance.
- [x] Evaluate policy on the owner thread against authoritative state before handler execution.
- [x] Return structured policy rejection without invoking handlers or mutating state.
- [x] Implement actor policy evaluation on the owner thread, before handlers.
- [x] Ensure policy-rejected commands do not mutate state or invoke handlers, and expected rejection is represented as a result.
- [x] Initially use Current for lightweight read paths; stable world data was subsequently moved to purpose-specific typed queries.
- [x] Keep the existing terminal command dispatcher separate; no game-specific commands are added before the pipeline is ready.

**Acceptance criteria**
- [x] Tests prove command handlers execute on one dedicated owner thread.
- [x] Concurrent callers submit safely and commands execute in FIFO acceptance order.
- [x] The owner thread yields after each bounded batch; fixed-step fairness is completed with M2 tick processing.
- [x] Actor policy is evaluated against authoritative state before handlers and is not duplicated in handlers.
- [x] Policy-rejected commands do not mutate state, invoke handlers or throw for expected gameplay conditions.
- [x] Current is immutable and atomically replaced after each processed batch.
- [x] A successful task result is not observable before the resulting Current snapshot and events have been published.
- [x] Event delivery is ordered and asynchronous; a slow observer cannot block command processing. A slow observer may delay other observers on the event-delivery worker.
- [x] A new subscriber receives no replay and can initialize from Current.
- [x] Current contains only frequently changing dynamic state; stable world reads use typed queries through the shared mailbox and do not mutate state.
- [x] Disposal stops acceptance and resolves outstanding work according to the documented lifecycle contract.

**Known limitation:** command execution is not transactional. A handler that mutates state and then throws can leave partial changes in live state. Failed commands discard staged events, but event sequence numbers may have gaps. Handlers should validate before mutation and avoid throwing after partial changes; this discipline is not enforced by Core.

**Outcome:** one testable application API through which every actor can request state changes and observe consistent state.

### M2 — Tick processing, game clock and simulation
**Status: Complete on `feature/m2-game-clock-simulation`**

- [x] Establish the four-phase tick lifecycle, including an explicit consequence-evaluation extension point.
- [x] Add monotonic game clock with stopped/running/paused states and SpeedMultiplier (default 1.0).
- [x] Preserve clock semantics: zero multiplier freezes advancement; negative/non-finite values are invalid; speed changes apply prospectively; paused and offline time are excluded.
- [x] Accumulate elapsed game time into fixed steps, retaining fractional remainder and complete-step backlog.
- [x] Bound catch-up work and command batch size so neither input nor simulation starves the other.
- [x] Advance simulation time only when a fixed step succeeds.
- [x] Integrate existing Domain simulation boundary without giving Domain clock/thread dependencies.
- [x] Buffer typed facts from successful commands and simulation steps, process them on the owner thread, and publish consequence events in deterministic sequence with the resulting snapshot.
- [x] Add deterministic clock/time-provider test infrastructure.

**Initial runtime defaults:** 50 ms fixed step (20 steps per simulated second), with at most four simulation steps processed in one owner-loop iteration. Both values are configurable through `GameRuntimeOptions`.

**Acceptance criteria**
- [x] Tick phase order is tested explicitly across all four phases, including snapshot/event publication before command completion.
- [x] Bound command batches and catch-up steps; verify queued commands are processed ahead of accumulated simulation backlog.
- [x] Failed simulation steps do not consume simulation time or publish partial state.
- [x] Pause/resume/speed changes have deterministic, tested semantics.
- [x] Publish one immutable snapshot for each completed fixed simulation step.
- [x] System commands created during a tick are deferred to the next batch.

**Outcome:** deterministic, fair, fixed-step processing with pause and game-speed control.

### M3 — Timed operations and first gameplay vertical slice
**Status: Complete on `feature/m3-timed-operations-gameplay`**

- [x] Introduce in-memory world-managed timed-operation state and lifecycle. In-flight operation persistence is excluded from M5 and remains a separate future feature.
- [x] Register operations through commands and advance them from fixed simulation steps.
- [x] Keep original SubmitAsync tasks pending until their timed operation completes and its completion tick is published.
- [x] Define explicit interruption/cancellation semantics: operations record their initiating Actor, can be canceled individually or by owner lifetime, and resolve cancellation/completion serially on the game thread.
- [x] Ensure canceled operations produce no gameplay effects or completion facts/events; completed outcomes are applied exactly once. Distinguish cancellation from an unsuccessful completed hack attempt.
- [x] Provide actor-owned cancellation so an actor's lifetime can cancel its active operations. The scripting-specific lifetime integration is implemented and validated in M4. Wire terminal Ctrl+C to cancellation of terminal-owned operations.
- [x] Implement the first vertical slice foundations: load the initial `home`/`foodnstuff` network, inspect it with `network`, perform a basic timed hack, apply the reward and expose the resulting state in `status`.
- [x] Implement the initial hack mechanics as an isolated Domain rule with configurable duration, success probability, reward fraction and security increase; inject randomness through a Core-owned source.
- [x] Reuse the centralized actor-policy hook from M1; concrete capability rules remain deferred until gameplay requires them.

**Acceptance criteria**
- [x] Timed operations progress only with processed game time and respect pause/speed.
- [x] Completion is deterministic and produces ordered facts/events.
- [x] A caller cannot observe a completed result before the completion snapshot is published.
- [x] Cancellation and completion races are deterministic: only one terminal transition wins on the game thread.
- [x] Canceling a running operation prevents its gameplay outcome and completion facts; it does not roll back an already completed operation.
- [x] A completed but unsuccessful hack attempt is reported separately from cancellation.
- [x] Manual terminal Ctrl+C cancels all operations owned by that terminal through the same owner-serialized operation lifecycle. Script-lifetime cancellation is validated in M4.
- [x] In-flight operations are not persisted or restored in M3; their persistence remains a separate future feature beyond M5.
- [x] The vertical slice is testable end to end through IGame without directly accessing Domain.

**Outcome:** first playable gameplay action using the new runtime architecture.

### M4 — Minimal scripting framework and architecture validation
**Status: Complete on `feature/m4-roslyn-scripting`**

Build the smallest executable C# scripting slice around the M3 hack operation. Roslyn compiles player-authored C# statements into an in-memory assembly; a generated async entry point runs the script against the narrow ScriptApi contract. The assembly is loaded into a collectible context and unloaded when execution finishes.

- [x] Introduce `NullByte.Scripting` and `NullByte.Scripting.Tests`.
- [x] Expose only `HackAsync(hostname)`, an immutable `ScriptHackResult` and `Print(message)` through `NullByte.ScriptApi`.
- [x] Compile C# source with Roslyn, including ordinary using directives and type declarations needed by a simple script.
- [x] Execute a showcase script that awaits `HackAsync` and prints its result only after the timed operation completes.
- [x] Keep the no-argument terminal `hack` command and script API's `HackAsync()` as separate adapters into the same current-server `HackCommand` and handler. Do not duplicate gameplay logic.
- [x] Submit script-originated work as `Actor.Script(id)`; route it through `IGame` and centralized actor policy.
- [x] Compile scripts against ScriptApi and a deliberately small allow-list of platform assemblies, without references to Core or Domain. The scripting host may depend on Core and ScriptApi, but not Domain, Infrastructure or Presentation.
- [x] Forward script output through a Presentation adapter into the existing terminal transcript with a distinct output kind.
- [x] Add temporary WPF Run showcase script and Stop script actions.
- [x] Support script completion, compiler/runtime failure and script-lifetime cancellation. The WPF workspace provides Run and Stop actions; stopping a script cancels operations owned by its actor, and `RunAsync` waits for Core to process owner-scoped cancellation before returning.
- [x] Keep the compiler reference list deliberately small. It is an API exposure measure, not a security sandbox; execution budgets and stronger isolation are later work.

**Acceptance criteria**
- [x] The same hack gameplay implementation is reached from both the terminal command and showcase script.
- [x] A script's awaited hack completes only after its outcome, snapshot and event have been published.
- [x] Game-facing script calls use ScriptApi contracts; the script compilation references do not include Core or Domain assemblies.
- [x] Script submissions use `Actor.Script(id)` and the normal centralized actor-policy pipeline.
- [x] Script output appears in the existing terminal transcript with its own semantic output kind.
- [x] Script cancellation cancels its pending actor-owned operation; compiler and runtime failures are surfaced without corrupting game state.
- [x] The collectible script load context is released after execution.
- [x] Tests cover compilation, script API execution, awaited hack completion, output ordering and architecture boundaries.

**Outcome:** a working terminal-and-C#-script vertical slice that proves both consumers share the same gameplay implementation.

### M5 — Persistence and restoration
**Status: Complete on `feature/m5-persistence-reconciled`**

- [x] Adapt Infrastructure versioned serialization and atomic storage to the new runtime snapshot.
- [x] Persist the durable state currently modelled by the runtime (player money, servers, network connections, creation time and complete clock progress).
- [x] Preserve content identity and explicit save-version migrations. Saves with missing or unknown content identity are rejected; format migration does not infer compatibility.
- [x] Restore state and clock as one validated transition, replacing the active session only after a new runtime has been reconstructed.
- [x] Provide unlimited named manual slots and one reserved autosave slot updated every five minutes and once more during orderly shutdown.
- [x] Retain one backup generation when replacing an existing save slot, including autosave; do not expose backups as slots.
- [x] Confirm before overwriting an existing manual save.
- [x] Restore the autosave before showing the main window; start a new game when no autosave exists, and preserve a failed autosave while disabling automatic writes for that run.
- [x] Provide Settings UI for creating, listing, loading and deleting saves, including confirmations and autosave status; expose independent periodic-autosave and startup-restore/shutdown-save preferences, both enabled by default.
- [x] Keep application preferences separate from game saves; a loaded save's speed takes precedence for that session without changing the new-game default.
- [x] Do not persist active timed operations or running scripts in M5. Their persistence remains a separate future feature; never serialize .NET tasks or execution continuations.
- [x] Ensure failed restore leaves the active game unchanged.

**Acceptance criteria**
- [x] Save/load round-trips the currently modelled player, network and clock state.
- [x] Restore validates save version and exact content identity before replacing state; legacy saves with unknown identity are rejected.
- [x] No mixture of wall-clock elapsed time and unprocessed simulation time is persisted.
- [x] Malformed saves, content-identity failures, runtime-construction failures and cancellation before replacement leave the active session untouched.
- [x] Successful restore replaces the active runtime and disposes the previous game.
- [x] Manual slots can be created, listed and deleted; autosave is protected from deletion.
- [x] Replacing a slot retains the immediately previous save as a single-generation backup; backup staging failure leaves the current save untouched.
- [x] Existing manual saves require overwrite confirmation.
- [x] Periodic autosave runs every five minutes when enabled, reports status/failure and continues after an unsuccessful attempt; automatic startup restoration and final shutdown saving are independently configurable.
- [x] Settings exposes save management and preserves the application speed preference when loading a save.
- [x] Snapshot tests verify consistency at publication boundaries, between ticks, during an in-progress simulation step and after speed changes.
- [x] Active timed operations and script execution state are not serialized or restored.

**Outcome:** reliable save/restore of the currently modelled durable runtime state, with explicit boundaries for future persistence features.

### M6 — Terminal command infrastructure
**Status: Complete**

Build a reusable terminal command framework in Core and migrate the existing terminal commands to it. This milestone is an architectural enabler, not a gameplay feature expansion: preserve the externally observable behavior of the six original commands (`help`, `clear`, `status`, `network`, `hack` and `cancel`) and add an application-lifecycle-aware `exit` command without introducing new gameplay mechanics.

The new command-object, parser and per-command-completer design remains authoritative. Use `Version0_8` as a functional reference, not as an architectural template. The Core registry now owns canonical names, aliases, multi-word paths and argument metadata. Dispatch, generated help and completion all use that registry.

**M6 scope**

- [x] Extend command metadata and registration to support canonical names, aliases and multi-word command paths. Resolve aliases to one canonical command; reject ambiguous or duplicate registrations.
- [x] Add concise argument metadata (such as argument name, description and required/optional status) so help and completion can describe registered commands. Keep command-specific validation close to each command; do not introduce a generic validation framework without a concrete need.
- [x] Define presentation-neutral command contracts, command metadata and registration.
- [x] Implement a shared shell-style tokenizer and parser with positional arguments, single/double-quoted arguments, empty quoted arguments and escaped characters.
- [x] Ensure execution parsing rejects malformed/incomplete input while completion parsing accepts incomplete input and reports caret-relative replacement information.
- [x] Ensure actual dispatch uses the shared parser; do not split input independently in the dispatcher.
- [x] Extend completion to understand canonical command names, aliases and multi-word command paths, while retaining per-command completers and moving network/filesystem completion to asynchronous typed queries.
- [x] Add command-name completion and command-specific argument completion infrastructure, including the initial server-hostname provider for `hack`.
- [x] Migrate the six existing commands to registered command handlers while preserving output, clear behavior, asynchronous hack completion/progress, session-change updates and cancellation behavior.
- [x] Keep command execution routed through the existing `IGame` command pipeline; terminal command adapters must not mutate Domain state directly.
- [x] Integrate completion into WPF: caret-aware input editing, Tab/Shift+Tab suggestion navigation, explicit selection/application, Escape dismissal, caret/replacement handling and suggestion presentation.
- [x] Polish terminal input interaction: append whitespace after accepting a completion, auto-apply a single unambiguous suggestion, keep the selected suggestion visible while navigating, and support session-only command history with Up/Down navigation and draft restoration.
- [x] Add `exit` (aliases `quit` and `bye`) as a registered terminal command. Keep Core dependent only on `IApplicationLifetime`; let the WPF adapter request a normal main-window close.
- [x] Add focused registration, parser, dispatch, completion, migration and presentation regression tests.
- [x] Update architecture and codebase documentation as implementation progresses.

**Acceptance criteria**

- [x] Commands are discovered through registration and metadata rather than a hardcoded dispatcher switch.
- [x] Registering a command is sufficient for it to appear in generated help and command-name completion.
- [x] Aliases resolve to the canonical command and are handled consistently by dispatch, help and completion.
- [x] Multi-word command paths can be registered, resolved and completed without confusing argument parsing.
- [x] Argument metadata is available to help/completion; invalid arguments produce a useful terminal error and do not submit a game command.
- [x] Quoted and escaped arguments are tokenized correctly during actual execution, including spaces and empty quoted values.
- [x] Execution and completion use the same tokenization rules; malformed execution input is never submitted.
- [x] Completion supports incomplete quoted input, caret-relative replacement and command-specific suggestions from immutable published state.
- [x] The `hack` command offers hostname completion through `GetNetworkOverviewQuery`.
- [x] All six existing commands retain their externally observable behavior, including asynchronous operation progress/completion, Ctrl+C cancellation and session replacement.
- [x] Terminal commands use typed `IGameQueries` requests or typed state-changing requests through `IGame`; they do not mutate Domain state directly.
- [x] Core has no WPF dependency; WPF owns interactive input and suggestion presentation.
- [x] Opening or cycling a multi-match completion list changes only the highlighted suggestion; it does not edit the command input. Enter or double-click applies the highlighted suggestion, while Escape dismisses the list and preserves the original input. A single unambiguous suggestion is applied automatically without displaying the list.
- [x] Completion acceptance appends a separator when needed so the next argument can be completed immediately.
- [x] Keyboard navigation keeps the selected completion visible, and Up/Down browse submitted commands when the completion list is not active.
- [x] Command history is scoped to the application session, ignores empty input and consecutive duplicates, and restores the unfinished input when navigating back to the newest entry.
- [x] `exit`, `quit` and `bye` request shutdown through the application-lifetime port; invalid arguments do not request shutdown.
- [x] Tests cover registration/resolution, parser behavior, dispatch, completion, lifecycle and the migrated commands.

**Explicitly deferred**

- Capability/program/debug-mode availability restrictions and hidden-command policy, until progression and debug-command requirements are concrete.
- Hotkey bindings, until the application-level hotkey interaction is designed.
- File/directory path completion and other domain-specific completion sources, until their corresponding commands are introduced.
- Additional gameplay command families and their completion providers.
- Command chaining, pipes, shell scripting and a general-purpose shell language.

**Implementation steps**

1. **M6.1 — Command contracts and registration:** complete. Descriptor/registry support aliases, multi-word paths and concise argument metadata, with focused resolution and ambiguity tests.
2. **M6.2 — Tokenizer and parser:** complete. The dispatcher uses the shared strict parser; completion uses the same tokenization rules in tolerant mode.
3. **M6.3 — Completion infrastructure:** complete. Command/alias/path matching and command-specific completion are supported.
4. **M6.4 — Command migration:** complete at the M6 baseline. `help`, `clear`, `status`, `network`, `hack` and `cancel` were migrated; M7.1 later removes `network` and adds the navigation commands.
5. **M6.5 — WPF completion integration:** complete. WPF delegates completion to Core, opens and cycles the suggestion list with Tab/Shift+Tab without applying a multi-match suggestion, applies only an explicitly selected suggestion, and dismisses suggestions when input changes or Escape is pressed.
6. **M6.6 — Terminal input polish and command history:** complete. Enter and double-click apply the highlighted suggestion; Escape dismisses the list without changing the input. Accepted suggestions add a trailing separator, unique suggestions are auto-accepted, keyboard selection stays visible, and session-only Up/Down history restores the unfinished draft and suppresses consecutive duplicates. The registered `exit` command (aliases `quit` and `bye`) requests shutdown through the application-lifecycle abstraction.

**Outcome:** terminal functionality runs through an extensible, testable command system with consistent parsing, metadata-driven help, contextual Tab completion, session-only command history and a clean application-shutdown request.

### M7 — Gameplay feature port
**Status: Complete**

Port the gameplay systems from the legacy `Version0_8` branch into the new WPF runtime. The legacy branch is a behavioural reference only: gameplay state and rules belong in Domain, orchestration in Core, and terminal commands are adapters over the typed `IGame` command pipeline. Each implementation slice must remain independently testable and mergeable.

**M7 scope**
- [x] Player domain state: discovered servers, skills and current location, with the home server explicitly identified by authored content.
- [x] Network navigation: `scan`, `analyze`, `connect` and `home`.
- [x] Server actions: `hack`, `grow`, `weaken` and `backdoor`.
- [x] Programs: `nuke`, port openers and the graphical network map.
- [x] File and directory gameplay.
- [x] Botnet gameplay.
- [x] Cloud-server gameplay.
- [x] Work, study, training and crime activities.
- [x] Factions and Faction Work

**Acceptance criteria**
- Gameplay rules are implemented in Domain and reached through Core commands; terminal adapters do not mutate Domain state.
- Player discovery and location are durable and restored with the save.
- Network presentation exposes discovered servers and only links between discovered servers; persistence retains the complete authored network.
- Timed actions use the existing game clock, operation ownership and cancellation lifecycle.
- The old implementation is used to verify observable gameplay behaviour, not copied as an architectural dependency.
- Each feature slice has focused Domain/Core/terminal tests and updates authoritative documentation.

**Implementation steps**
1. **M7.1 — Player network state and navigation:** complete. Add discovery/current/home state, explicit home-server authoring, `scan`, timed `analyze`, `connect` and `home`. Remove the terminal `network` listing command; the network map returns later as a Program.
2. **M7.2 — Server actions:** complete. Add shared Domain balance/skill/server-operation formulas and Hack/Grow/Weaken/Backdoor mechanics; persist all six skill experience values; integrate timed terminal actions and direct connections to backdoored servers. Analyze uses a fixed two-second duration; manual actions use one thread.
3. **M7.3 — Programs and network map:** complete. Add authored M7 program definitions and mock capability IDs in Content, a Core-owned immutable catalog projection, temporary ownership state, Dark Web purchases, five port-opening terminal programs, purchasable NUKE/root-access operation, a purchase-gated WPF discovered-network map, and save-format v8 persistence/migration. The temporary unlock checks are deliberately isolated for replacement by the M8 capability system.
4. **M7.4 — Virtual file system and file commands:** complete. Add the per-server virtual file system, working-directory behavior, the nine file commands and save-format v5 migration. This slice excludes `edit`, script execution/management, scripting runtime changes, capabilities, progression and narrative integration.
5. **M7.5 — AvalonEdit workspace and virtual file integration:** complete. Integrate AvalonEdit as a general-purpose WPF editor with theme-aware C# highlighting, document lifecycle, undo/redo and search/replace. Add typed Core read/write commands over the existing Domain VFS, with unsaved-change prompts and protections against saving an opened document into a different game session or server. Presentation must not access Domain state or the VFS directly.
6. **M7.6 — Botnet:** complete. Port botnet management and passive-income mechanics.
   - Keep botnet self-contained: it does not read or write progression state, unlocks, milestones, narrative state or narrative events. Its menu entry is always available, including before the first node is purchased. Cloud Servers are deferred to M7.7.
   - Keep ownership in the intended layers: Domain owns the botnet, ordered nodes, upgrade limits, formulas and passive-income simulation; Core exposes purchase and upgrade commands through the normal game command mailbox.
   - Publish only botnet lifetime earnings in `GameDynamicView`. Read node count, production, node details and upgrade costs through `GetBotnetStateQuery` on activation and after botnet commands. Read stable labels, descriptions and limits through `GetBotnetConfigurationQuery`.
   - Calculate passive income from simulation elapsed time; do not introduce an independent timer.
   - Preserve the legacy `Version0_8` balance: 1.5 base money/second, 1,000 first-node cost, 1.85 node cost growth, initial upgrade costs 500 / 30,000 / 500,000, and caps of level 200, RAM 64 and cores 16.
   - Use the existing decimal player-money balance for purchases and earnings. Keep formula values as double for parity with legacy formulas and convert at the command/simulation boundary.
   - Persist ordered node stats and lifetime earnings in save format v6. Migrate v5 and earlier saves to an empty botnet; restoring a save must not award income. M7.8 advances the current save format to v7.
   - Present botnet management on a dedicated page within the existing workspace content area; do not gate it behind progression.
   - Keep Cloud Servers, botnet scripting APIs, narrative content, progression integration and a general-purpose progression/modifier framework out of scope.
7. **M7.7 — Cloud Servers:** complete. Player-owned cloud servers are ordinary Domain `Server`s flagged `IsCloudServer`: purchased (max 5, $100,000 base doubling per owned server) at RAM tiers 8–256 GB with summed intermediate upgrade costs, rooted, discovered and connected to the home server; RAM upgrades step to the next tier and renames preserve identity and connections. Domain owns `CloudServerFormulas` and the authored balance values; Core purchase/upgrade/rename commands and `GetCloudServersQuery` run on the owner thread; the workspace menu has an always-available Cloud Servers page (no progression gating, matching the Botnet page). Save format v9 persists the cloud flag (v8 and older migrate to non-cloud); prestige installation resets cloud servers with the rest of the network state. Terminal commands, scripting APIs, network-map markers, capability gating and script RAM allocation remain deferred (M8/M9), as in the Botnet slice.
8. **M7.8 — Work, Study, Training and Crime:** complete. Authored definitions are mapped into immutable Domain concepts; Core commands and queries use the bounded owner-thread mailbox; the existing fixed-step simulation advances courses, company work and individual crime attempts using the persisted random sequence. One global activity can run focused or in the background (80% rewards), companies retain reputation/employment, crimes repeat by default or stop after one attempt, and save format v7 restores active progress in background mode. The Work, Study, Training and Crime workspace entries share live activity status and expose costs, requirements, rewards and crime chance. Faction work and faction state are excluded.
9. **M7.9 — Factions and Faction Work:** implemented. The faction and augmentation catalogues are authored and validated; faction invitations, membership and enemy restrictions are implemented; Hacking, Field and Security faction work awards reputation and skill experience; the Factions and Augmentations workspace pages expose membership, work and augmentation purchases. Augmentation purchasing checks faction reputation, prerequisites and money, supports ordered/repeatable purchases with legacy pricing growth, and persists the queue alongside faction and installed-augmentation state. Installed augmentation effects are combined multiplicatively into an immutable modifier snapshot and applied across skill, server-operation, activity and botnet formulas. Prestige installation starts a fresh runtime, installs the queue, converts run reputation into discrete permanent favor using authored thresholds, and preserves installed augmentations, purchased programs and home-server files/directories. Money, skills, employment, faction membership/invitations/reputation, botnet and network progress reset to the authored new-game state. The operation saves the replacement autosave before swapping sessions. Narrative integration and general-purpose progression/capability frameworks remain in M8.

**Outcome:** the legacy gameplay loop is available through the new Domain/Core runtime without reintroducing the old console architecture.

### M8 — Progression, facts and narrative runtime
**Status: In progress on `feature/m8-facts-content`; M8.3 play-tested and accepted**

**Current implementation:** M8.1 facts/content foundations and M8.3 authored narrative events, discoveries and durable delivery are implemented. M8.2 provides Tutorial/Freeplay progression, capability derivation and the audited legacy unlock sequence for registered terminal commands. The first resolved hack in a new run is guaranteed to succeed; rejected commands and cancelled operations do not consume the guarantee, and the state is persisted. WPF/ScriptApi capability enforcement, dialogue, journal, and remaining persistence/prestige hardening are still pending. See `M8_SPECIFICATION.md` for details.

- Extend the typed fact vocabulary to cover additional completed gameplay outcomes.
- Implement fact buffering and consequence evaluation in the tick phase.
- Map validated authored progression definitions into Core-owned runtime representations.
- Implement milestone completion and capability availability.
- Add authored narrative events and discoveries in separate `narrative/events.json` and `narrative/discoveries.json` files, with no embedded default events; missing referenced files are load errors.
- Load and validate narrative content through the shared typed Condition model and typed gameplay Facts, with explicit versioned content migrations.
- Produce presentation-neutral delivery items and define acknowledgement/retry behavior.
- Persist durable progression and discovery state, not transient fact notifications.

**Acceptance criteria**
- Facts are emitted only after successful state transitions.
- Fact processing is ordered and deterministic.
- Milestones/capabilities and narrative deliveries are covered by focused tests.
- Content definitions remain outside Core/Domain compile-time dependencies.
- Presentation delivery does not execute on the game thread.

**Outcome:** authored progression and narrative react consistently to gameplay.

### M9 — Scripting and extended gameplay
**Status: Implemented on `integration/m9-scripting` (Slices 1–4; CI green, PR preparation). M8 is not a prerequisite (see DECISIONS ## 41–45).**

**Slice 1 (implemented):** `Hack/Grow/Weaken/Backdoor/Nuke/OpenServerPortCommand` accept an optional hostname resolved by `ServerTargetResolver` (explicit hostnames must be discovered; missing targets the current server, so terminal behaviour is unchanged) and hack/grow/weaken accept thread counts validated in-handler and passed to the already thread-aware Domain mechanics. `SleepCommand` is a no-op timed operation. `GetServerDetailsByHostnameQuery` mirrors the by-id query and `ServerDetailsView` carries port names/required ports. Port names cross Core as strings (command, result, view), matching the save representation. ScriptApi gains the server-action verbs, inspectors, `ScanAsync`, `SleepAsync`, `Print(object?)` and `[RamCost]`; the Scripting adapter routes them through `Actor.Script(id)` commands/queries and maps results to `ScriptApiException` codes. The compiler runs the ported security analyzer (NB1007 banned access, NB1008 blocking waits, NB1009 non-cooperative loops) and RAM analyzer (1.6 base + distinct-method costs, calculated but not enforced/allocated in this slice) with structured diagnostics. Tests: `ServerActionTargetingTests` (Core), extended `ScriptHostTests` and new `ScriptCompilerTests` (Scripting).

**Slice 2 (implemented):** `ScriptService`/`ScriptProcessManager` in Scripting launch background processes from virtual files: the host server must be discovered and rooted, the static RAM cost × threads must fit the host's free RAM (reserved in-memory by running processes, released on exit/kill; `GetServerUsedRamAsync` and `free` report it), filename/args/threads/PID are held per process, output and started/completed/failed notifications flow through the Core `IScriptLauncher` port events, and Presentation forwards output/failures into the terminal transcript. An empty script hostname now defaults to the process host server (showcase runs keep the current-server default); launch threads are the minimum for timed actions. `#include` libraries resolve through Core file queries with cycle/depth/missing/library-shape diagnostics (NB1001–NB1006) and count fully in RAM/security analysis. Terminal `run [-t n] [args...]`, `mem`, `free`, `ps`, `kill` and `killall` live in Core against `IScriptLauncher` (null implementation when no scripting host is composed), resolving the current server/hostname and working-directory-relative paths via queries. Scripts gain `RunAsync` (same host), `ExecAsync` (named host), `PsAsync`, `Kill`, `KillAll`, `ScriptRunningAsync` and `GetScriptRamAsync` (0 when unmeasurable/unavailable-launcher cases throw `script-launch-not-available`). Session replacement cancels all processes; processes are not saved or restored. Tests: `ScriptServiceTests` and include cases in `ScriptCompilerTests` (Scripting), `ScriptTerminalCommandTests` (Core, stub launcher).

**Slice 3 (implemented, 3a+3b):** Sub-API adapters over existing queries/commands. 3a: `Player` (money from the dynamic view, skills from `GetSkillProgressQuery` + dynamic XP), `Files` (list/read/write/delete/move/copy via the new targeted `ServerFileCommand` in Core — explicit discovered server, root-relative paths, structured codes; missing files read as null/false), `Botnet` (state query + purchase/upgrade commands, failures reported in the result), `Cloud` (servers query + purchase/next-tier upgrade/rename commands resolved by hostname; used RAM from the launcher). 3b: `Activities` (configuration/state/skills queries + start/stop commands; background mode always; cheapest eligible facility default; `CrimeAsync` polls state to resolution with XP deltas from the dynamic view), read-only `Factions` and `Augmentations` (state queries; `RankCount`/`Enemies` view fields added). Tests: `ServerFileCommandTests` (Core), `ScriptSubApiTests` (Scripting, full-catalog harness).

**Slice 4 (implemented):** `ScriptRestrictedActorPolicy` is composed by `GameFactory` for production games: script actors are rejected (`script-command-forbidden`) for `AddPlayerMoneyCommand`, `PurchaseProgramCommand`, `PurchaseAugmentationCommand`, `JoinFactionCommand`, `StartFactionWorkCommand`, `EvaluateFactionInvitationsCommand`, `FileOperationCommand` and `EditorFileCommand`; all other actors/commands pass through. Tests: `ScriptRestrictedActorPolicyTests` (unit + pipeline integration proving no handler runs and money is unchanged for scripts, while UI still works). Deferred/documented limitations: no rate limiting or capability rules (M8), no forced CPU interruption or execution-time budget (cooperative cancellation + compiler loop check only), RAM reservations are session-local; running processes are saved as launch records and started anew on load (DECISIONS ## 48).

Implemented in Slices 1–4 above: ScriptApi extension, `Actor.Script(id)` runtime integration, script lifetime/operation cancellation semantics, Domain-free script boundary, coherent tested slices, and assembly-separation-as-boundary. Remaining (not in M9 as implemented): capability enforcement (M8), rate limits and execution-time budgets beyond cooperative cancellation and RAM reservation.

**Acceptance criteria**
- Scripts can query published state and submit commands through the same game pipeline.
- Actor policy is enforced consistently with terminal and UI submissions.
- Stopping a script cancels all its active operations and prevents further script execution.
- Individually canceling an operation cancels only that operation; the script can catch the cancellation and continue.
- Script and manual operations share the same completion/effect semantics.
- CPU-bound or runaway scripts cannot silently monopolize the game loop.
- Script failures are contained and observable without corrupting game state.

**Outcome:** scripts and extended gameplay use the same authoritative runtime.

### M10 — Content tooling and external integrations
**Status: Planned**

- Rebuild the ContentEditor against Content definitions and validation, without coupling it to live Domain state.
- Add authoring support for network, progression and narrative content.
- Reconnect VS Code only through a newly designed application-level protocol.
- Complete packaging, diagnostics and release readiness for the new WPF game.

**Acceptance criteria**
- Content tooling edits and validates authored data independently of a running game.
- External integrations use documented application contracts.
- Build, tests, save compatibility and packaging are verified.

**Outcome:** the runtime is supported by an independent authoring and integration workflow.

## 7. Observable stream implementation constraint

- Core exposes `IGame.Views` and `IGame.Events` as standard .NET observables while retaining separate channel-based delivery implementations.
- Snapshot delivery is bounded and coalescing; event delivery is ordered and unbounded. Both capture subscribers at publication, do not replay, isolate observer exceptions and run callbacks away from the game owner thread.
- `NullByte.Presentation` references `System.Reactive` for consumer-side composition and UI scheduling. This is an intentional learning objective; Core remains Rx-free and retains its explicit channel semantics.

## 8. Development and test conventions

- Test names use `MethodName_StateUnderTest_ExpectedBehavior`.
- Every test project has a project-local `Infrastructure/` folder for reusable setup.
- Prefer deterministic tests with controlled time; avoid wall-clock sleeps.
- Put tests at the layer that owns the behavior and add integration tests for cross-layer guarantees.
- Preserve existing WPF, Domain, Content and Infrastructure tests while updating stale runtime assumptions.
- Update `ARCHITECTURE.md`, `CODEBASE.md`, `ROADMAP.md` and `DECISIONS.md` whenever implementation changes the agreed boundaries or status.

See `DEVELOPMENT.md` for build, formatting and workflow commands.


## Authored activity content pipeline

Activity definitions are authored in the file named by the `activities` entry in `Content/manifest.json` (currently `Content/activities.json`), alongside `Content/network.json`. The manifest is the source of the activity file path; Infrastructure resolves that path rather than hard-coding the filename. The WPF application and Infrastructure tests copy the manifest and referenced content files to the output `Content/` directory. `NullByte.Content.Activities` owns the strongly typed authored definitions and their validation; Infrastructure loads and validates the JSON and maps it to the Core-owned `IActivityCatalogProvider` DTO contract. Core's `GameFactory` requires this provider and maps the validated definitions into the Domain runtime catalogue. There is no embedded-resource loader or built-in `ActivityCatalog.Default` fallback; game creation, simulation and save restoration require an explicitly supplied catalogue. Course definitions can restrict their eligible facilities through `allowedFacilityIds`; the free `computer-science` course is restricted to `rothman-university`, and the restriction is enforced in both activity selection and command/restoration validation. Faction content remains outside M7.8.

## Authored balance configuration

Balance tuning is authored in `Content/balance.json`, referenced by the `balance` entry in `Content/manifest.json`. Infrastructure deserializes and validates the content-owned balance definition and returns a Core-owned immutable DTO through `IBalanceConfigProvider`, without depending on Domain. `GameFactory` maps the DTO to Domain `BalanceConfig`. The WPF composition root supplies the provider to `GameFactory`, which loads one configuration for the application content set and shares it with every formula and simulation component created for a game. Balance remains separate from application settings and save snapshots; changes are content changes and must advance the existing manifest `contentVersion`. Runtime reload, alternative balance profiles and mod tooling are deferred.
