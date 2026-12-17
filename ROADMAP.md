# NullByte Roadmap

**Status:** M1–M9 are implemented; M10–M12 are planned. Transactional rollback for partially mutating failed handlers, simulation steps or fact processing is not provided; see `ARCHITECTURE.md`.

This is the single maintained source for milestone status, scope and acceptance criteria. It covers the new WPF game-runtime development line; the previous console implementation on `Version0_8` remains a behavioral reference, not a dependency. `ARCHITECTURE.md` describes current contracts and boundaries, while `CODEBASE.md` maps the implementation.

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

## 2. Milestone overview

The table is the at-a-glance progress view; the detailed sections below are authoritative for each milestone's scope and completion criteria.

| Milestone | Focus | Status |
|---|---|---|
| M1 | Game runtime contract and command pipeline | Complete |
| M2 | Tick processing, game clock and simulation | Complete |
| M3 | Timed operations and first gameplay vertical slice | Complete |
| M4 | Minimal scripting framework and architecture validation | Complete |
| M5 | Persistence and restoration | Complete |
| M6 | Terminal command infrastructure | Complete |
| M7 | Gameplay feature port | Complete |
| M8 | Progression, facts and narrative runtime (M8.1–M8.6) | Complete |
| M9 | Scripting and extended gameplay | Complete |
| M10 | Content authoring tooling | Planned |
| M11 | External integrations | In progress |
| M12 | Packaging and release readiness | Planned |

M1–M9 are implemented. M11 is in progress; M10 and M12 remain planned. Previous WPF shell/domain/content foundations are described below and are not part of the M1–M12 runtime sequence.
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

## 6. Milestones, scope and acceptance criteria

Milestones are outcomes, not estimates. Each milestone is broken into small implementation steps before coding. M1–M12 are the new runtime sequence; previous milestone labels from earlier WPF work are historical and do not define this sequence.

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
**Status: Complete**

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
**Status: Complete**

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
**Status: Complete**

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
**Status: Complete**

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

**Implementation reference**

The completed implementation is mapped in `CODEBASE.md`; historical commit and review details remain in GitHub.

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

**Implementation reference**

The completed implementation is mapped in `CODEBASE.md`; historical commit and review details remain in GitHub. The purchase-gated network map page was later redesigned as a combined tactical graph / recon list full-window page (see `NETWORK_MAP_SPECIFICATION.md`).

**Outcome:** the legacy gameplay loop is available through the new Domain/Core runtime without reintroducing the old console architecture.

### M8 — Progression, facts and narrative runtime
**Status: M8.1–M8.6 complete**

**Implemented:** Typed facts, authored progression, Tutorial/Freeplay capability enforcement, narrative delivery and discoveries, graph-based dialogue, the SYSTEM channel, the Briefing Path journal, and persistence/prestige hardening. The first resolved hack guarantee and supported Version0_8 mappings have regression coverage. The detailed slice history and runtime verification are retained in the historical `M8_SPECIFICATION.md`.

Content-version migrations remain distinct from serialized save-format migrations. No no-op content migration is registered while the authored content remains at its initial version; add a concrete, deterministic migration and production registration when a content-version change requires state transformation.

**Outcome:** one coherent progression, narrative and persistence lifecycle with explicit compatibility and prestige semantics.

### M9 — Scripting and extended gameplay
**Status: Complete.**

M9 completes the player scripting runtime and its integration with the shared game API:

- ScriptApi exposes player, server-action, filesystem, botnet, cloud, activity, faction and augmentation operations through typed Core queries and commands.
- Scripts run as managed background processes with host-server RAM reservations, process identity, lifecycle notifications, output delivery, cancellation and terminal management commands.
- Script compilation validates host access, blocking operations, cooperative loops and RAM cost. Includes are resolved through the virtual filesystem and included in analysis.
- Script actor policy is enforced centrally. Running processes restart from persisted launch records after load; execution state is not serialized.

The detailed implementation and test history belongs in the source map and commit history, not in this milestone plan. Remaining limitations (including the absence of rate limiting and forced CPU interruption) are documented in the relevant architecture and decision records.

**Acceptance criteria**
- Scripts query published state and submit commands through the same game pipeline.
- Actor policy is enforced consistently with terminal and UI submissions.
- Stopping a script cancels its active operations and prevents further execution.
- Individually canceling an operation affects only that operation; the script can handle cancellation and continue.
- Script and manual operations share completion and effect semantics.
- Script failures are contained and observable without corrupting game state.

**Outcome:** scripts and extended gameplay use the same authoritative runtime.

### M10 — Content authoring tooling
**Status: Planned**

Provide an independent workflow for creating, editing and validating the game's authored content.

- Rebuild the ContentEditor against the current Content definitions and validation pipeline, without coupling it to live Domain state.
- Add authoring support for network content.
- Add authoring support for progression content.
- Add authoring support for narrative content.
- Ensure authored content can be consumed directly by the game.

**Acceptance criteria**
- Content can be edited and validated without running the game.
- The editor uses the same content definitions and validation rules as the runtime pipeline.
- Invalid content produces actionable diagnostics.
- Authored content can be consumed by the game without manual conversion.

**Outcome:** content creators have an independent, validated authoring workflow.

### M11 — External integrations
**Status: In progress**

Provide a supported application-level integration boundary for external development tools.

**Implementation progress:** The approved protocol specification, restricted integration actor, Core application operations, loopback WebSocket host, runtime start/stop/restart controls and initial automated tests are implemented. The clean TypeScript VS Code extension now has discovery/authentication, reconnect lifecycle, automatic multi-server workspace opening, a virtual filesystem, optimistic-concurrency saves, C# completion/hover/signature/definition providers, debounced compiler/analyzer diagnostics in the Problems panel, and protocol 1.1 server-pushed file-change notifications, protocol 1.2 diagnostics and protocol 1.3 filesystem mutations/RAM-cost/script execution, with its own cross-platform CI workflow. The host now tracks connection handlers through shutdown, cancels session-scoped operations on client disconnect, bounds concurrent requests and validates supplied Origin headers against loopback. The agreed remaining VS Code scope, deliberate deferrals, expanded acceptance coverage and final VSIX packaging step are consolidated in [M11_SPECIFICATION.md](M11_SPECIFICATION.md), §§13–15. M11 now includes complete filesystem operations, RAM-cost command/CodeLens, separate no-argument Run and Run with Arguments commands, regression/lifecycle acceptance tests, and a final packaged-install validation step.

- Design a new application-level protocol for external integrations.
- Document its contracts, lifecycle, compatibility and versioning.
- Reconnect the VS Code extension through the new protocol.
- Validate the integration independently of the WPF presentation layer.
- Complete M11.5 documentation and final acceptance review, then M11.6 VSIX packaging and clean-profile installation. The detailed implementation status, test coverage, deliberate deferrals and release checklist are maintained in [M11_SPECIFICATION.md](M11_SPECIFICATION.md), §§13–15.

**Acceptance criteria**
- External integrations use documented, versionable application contracts.
- The VS Code extension connects through the new protocol and supports its agreed workflows.
- Protocol behavior and proportionate integration lifecycle/security risks are covered by automated tests; broader stress and full-stack E2E tests are explicitly deferred in the M11 specification.
- The extension is packaged as a VSIX, installed into a clean VS Code profile and validated against its corresponding game build before M11 is marked complete.
- Integration contracts do not expose mutable Domain state or depend on WPF presentation types.

**Outcome:** external tools can interact with the game through a documented and maintainable contract.

### M12 — Packaging and release readiness
**Status: Planned**

Prepare the WPF game for distribution and operation outside the development environment.

- Complete application packaging and distribution workflow.
- Establish diagnostics suitable for distributed builds and support.
- Verify save compatibility and upgrade behavior for packaged releases.
- Validate the complete build, test and packaging workflow.

**Acceptance criteria**
- The application can be packaged and launched independently of the development environment.
- Distributed builds provide sufficient diagnostics to investigate startup and runtime failures.
- Save compatibility and upgrade behavior are verified for release artifacts.
- CI builds, tests and produces the expected package artifacts reproducibly.

**Outcome:** the game can be distributed and operated with a verified release workflow.

## 7. Outstanding work and technical debt

Individual follow-up tasks are tracked in GitHub Issues. This section is the roadmap-level index of known cross-milestone work; the linked issues are the authoritative task records.

### Save compatibility and migrations

- [ ] [#264 — Wire production content-version migration registration](https://github.com/lycilph/NullByte/issues/264). Deferred until an authored content-version change requires a state transformation. Add concrete deterministic migrations and production registration at that point; do not register a no-op migration. Content-version migrations remain separate from serialized save-format migrations.
- [ ] [#146 — Reset save game version to 1 (and discard migrations - and tests)](https://github.com/lycilph/NullByte/issues/146). Save-format migration cleanup/reset; this is separate from content-version migration.
- [ ] [#113 — Ids in save game file](https://github.com/lycilph/NullByte/issues/113). Follow-up around persisted content identity/version metadata and scripting API versioning.

Do not duplicate the detailed task descriptions here. Update the issue when work is completed, then update this index if the item is no longer outstanding.

## 8. Development and test conventions

Build, formatting, workflow and test conventions (including test naming and the test-project `Infrastructure/` rule) are canonical in `DEVELOPMENT.md`.

## Authored content

The manifest-driven activity and balance content pipelines are described in [CODEBASE.md](CODEBASE.md); milestone scope and acceptance criteria remain in §6.
