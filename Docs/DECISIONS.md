# NullByte Architecture Decisions

This document records active architectural decisions for the WPF rebuild. Historical decisions from the previous console implementation remain on `Version0_8`; they are not automatically requirements for the new runtime.

## 1. WPF is the host; the old game is a reference

**Decision:** Build the new game as a WPF application. Keep `Version0_8` as a separate reference baseline and do not port its runtime wholesale.

**Rationale:** The new application has different presentation and application boundaries. Selectively reimplement behavior against the new design.

**Consequences:** WPF owns composition and presentation only. Domain rules and game orchestration remain outside views and view models.

## 2. Preserve explicit project boundaries

**Decision:** Keep Presentation, Core, Domain, Content, ScriptApi and Infrastructure as separate responsibilities. Do not add a project without a concrete dependency or deployment reason.

**Rationale:** The boundaries keep authored data, live state, application orchestration, external mechanisms and script exposure independent.

**Consequences:** Core depends on Domain but not Content/Infrastructure/Presentation. Infrastructure implements Core ports and adapts Content. Domain is independent of application and infrastructure layers. Script runtime references ScriptApi.

## 3. One owner for mutable game state

**Decision:** A dedicated Core game thread is the sole owner of mutable live GameState. External consumers interact through asynchronous commands and immutable snapshots.

**Rationale:** Serial ownership avoids pervasive locks and makes state transitions deterministic. It also provides a clear place to coordinate commands and simulation.

**Consequences:** No mutable Domain entity crosses the application boundary. Handlers and simulation systems that mutate state execute synchronously on the owner thread. Typed read-only query handlers also execute on that thread through the shared mailbox and return immutable DTOs. Background work returns values; it never mutates live state.

## 4. Typed commands are the only state-changing entry point

**Decision:** Expose `IGame : IAsyncDisposable` with `SubmitAsync<T>(ICommand<T>, Actor, CancellationToken)`, the latest `GameDynamicView` through `Current`, and `Events`. `IGameSession` exposes the `IGameQueries` service belonging to the active runtime.

**Rationale:** Terminal, WPF, scripts and automated systems must use the same authoritative path. A single pipeline makes policy, ordering, costs, error semantics and publication guarantees consistent.

**Consequences:** Commands are typed intentions. Handlers are synchronous and run on the game thread. They do not perform I/O, await or call back into IGame. The Core terminal dispatcher parses terminal input into typed game commands and submits them through IGame. Core owns the terminal session, transcript and command orchestration; Presentation owns only the terminal view and transcript projection. Infrastructure remains responsible for external mechanisms such as persistence and authored-content loading.

## 5. Separate expected rejection from execution failure

**Decision:** `CommandResult<T>` distinguishes success, expected gameplay rejection and unexpected execution failure.

**Rationale:** Conditions such as insufficient money or missing capability are ordinary gameplay outcomes, not exceptional control flow.

**Consequences:** Expected rejection does not mutate state and is not thrown as an exception. Unexpected failures are reported distinctly. The current runtime does not provide transactional rollback: if a handler mutates live state and then throws, those mutations remain even though the command reports failure and staged events are discarded. Handlers should validate expected rejection conditions before mutation and avoid throwing after partial changes. This is a coding discipline, not an enforced atomicity guarantee. Event objects receive sequence numbers when staged, so failed commands can leave gaps in the event sequence.

## 6. Actor identity is metadata; policy is centralized

**Decision:** Each submission carries an Actor identifying Terminal, Ui, Script or System. Game construction requires an explicit `IActorPolicy`, evaluated on the game owner thread against authoritative state before handler execution. The current runtime uses the explicit `AllowAllActorPolicy.Instance` until concrete gameplay restrictions exist.

**Rationale:** The same gameplay command should not contain caller-specific branches. Policy must be evaluated against authoritative state without races, and the absence of restrictions must be an explicit composition choice rather than an implicit default.

**Consequences:** Policy returns an allow decision or a structured rejection with a stable code and safe message. Rejection becomes `CommandResult.Rejected`; the handler is not invoked and cannot mutate state or stage events. Policy implementations are deterministic and side-effect-free. Core does not isolate policy evaluation from live state, so policy implementations must not mutate it. Capability checks, script RAM charges, rate limits and actor-specific restrictions belong in the policy pipeline as gameplay requirements emerge. Handlers operate on gameplay intent and state, not actor kind.

## 7. Dynamic snapshots are immutable; typed queries share the mailbox

**Decision:** `IGame.Current` returns the latest immutable `GameDynamicView`, atomically replaced after each publication. On-demand reads use typed `IGameQuery<TResult>` requests and registered `IGameQueryHandler<TQuery,TResult>` implementations through `IGameQueries`. Commands and queries share the same bounded FIFO mailbox and game-owner thread. Query handlers are synchronous, read-only and return purpose-specific immutable DTOs.

**Rationale:** Frequently changing values need cheap snapshot publication; stable world data should be projected only when a consumer asks for it. Serializing queries with commands ensures they observe a coherent state without exposing mutable Domain objects or blocking the UI thread.

**Consequences:** `GameDynamicView` contains player money, skills, discovered-server count, active operations and botnet lifetime earnings only. Botnet node count, production, node details and upgrade costs are read through `GetBotnetStateQuery` on activation and after botnet commands. It excludes network/server collections, filesystem contents and stable player profile data. Query handlers execute on the owner thread, must be bounded and must not perform I/O, wait or mutate state. Query results complete after the corresponding dynamic snapshot and events are published. Query-only batches are processed while paused. Cancellation skips queued queries before execution; once started, a query runs to completion while the caller may cancel its wait. Unexpected query-handler exceptions fault only their query task and are reported; runtime-level failures fault all outstanding work.

## 8. Events are ordered facts delivered asynchronously

**Decision:** `IGame.Events` exposes immutable events in order. New subscribers receive no replay, except that the first subscriber receives the events published before it attached (decision 34). Observer callbacks run off the game thread.

**Rationale:** Events notify consumers about transitions; they are not the source of truth. Current supplies initial state, and slow UI/narrative/script consumers must not block the simulation.

**Consequences:** Event order follows applied transitions. Publication enqueues events into an ordered delivery stream; command completion does not wait for observers to finish. A successful command task and query task complete after the corresponding dynamic snapshot and events have been published to their streams.

## 9. Use bounded mailbox batches and a fixed tick order

**Decision:** Process a bounded FIFO batch of commands and queries and use this tick order:
1. Drain mailbox work.
2. Advance timed operations and simulation systems.
3. Evaluate facts, milestones and narrative consequences.
4. Publish snapshot/events, then complete callers.

**Rationale:** Bounded processing prevents command floods from starving simulation. A single tick publication boundary prevents consumers seeing partially processed state.

**Consequences:** Commands generated during a tick, including System commands, are queued for the next batch. Do not execute commands inline or re-entrantly. Queries execute at their FIFO position and are read-only. Query-only batches are still published when paused or between simulation steps. One dynamic snapshot represents a complete tick or mailbox boundary. Successful commands stage typed Domain facts; each simulation step returns its own typed facts. Core combines them into an immutable batch for an owner-thread consequence processor, which stages events published after direct command events and with the resulting snapshot. If a command batch has no simulation step, its facts are still processed before the command-boundary snapshot. Before M2 introduces ticks, M1 processes bounded FIFO command batches and publishes one snapshot per processed batch.

## 10. Fixed-step game time includes pause and speed

**Decision:** Use monotonic time and fixed-duration simulation steps. The game clock supports stopped/running/paused states and a SpeedMultiplier defaulting to 1.0. Zero freezes advancement; negative and non-finite values are invalid. Speed changes apply prospectively. Paused and offline time are excluded.

**Rationale:** Fixed steps provide consistent simulation inputs and deterministic tests. Explicit game speed preserves the previous game's intended time-control capability without coupling Domain to wall-clock time.

**Consequences:** Retain fractional time and a bounded complete-step backlog: game time beyond `MaximumAccumulatedTime` (default 5 s) is discarded and reported through `GameClock.DiscardedTime` so a stalled or overloaded loop cannot build an unbounded backlog. Advance processed simulation time only after a successful fixed step. Use a controllable time provider in tests. The initial fixed-step duration is 50 ms (20 simulated steps per second), configurable through GameRuntimeOptions. The initial owner-loop catch-up bound is four simulation steps per iteration, also configurable. Pause, stop and zero speed suspend processing without discarding accumulated backlog.

## 11. Timed actions are world state, not delayed tasks

**Decision:** Long-running actions such as hack/grow/weaken are registered as timed operations and advanced by fixed simulation steps. They are not implemented with Task.Delay. Every operation records its initiating Actor as owner. Individual cancellation and owner-lifetime cancellation are supported, and cancellation is serialized with completion on the game thread.

**Rationale:** Game actions must respect pause, speed, deterministic simulation and save/restore. Manual and scripted actions should share the same lifecycle and completion rules.

**Consequences:** The SubmitAsync task for a timed action remains pending until the operation completes, is rejected or is canceled, and the relevant publication has occurred. Operation state is explicit and exposed through immutable snapshots; M3 does not persist or restore in-flight operations. Their persistence remains a separate future feature beyond M5. .NET tasks are process-local and never persisted. Stopping a script cancels all active operations owned by that script. Explicitly canceling one operation does not stop its still-running script; the awaited call completes as canceled and the script may catch OperationCanceledException and continue. Script-lifetime cancellation terminates the script and cancels all its operations, even if script code attempts to handle an individual operation cancellation. Manual timed actions use the same operation lifecycle, with terminal Ctrl+C requesting cancellation of all operations owned by that terminal actor. Cancellation and completion race only on the game thread: whichever terminal transition is processed first wins. A canceled operation produces no gameplay outcome or completion facts; a completed operation applies its outcome exactly once. An unsuccessful completed hack attempt is distinct from a canceled hack. Cancellation before command acceptance prevents registration; after acceptance, owner/operation cancellation is delivered to the game runtime rather than merely abandoning the caller's wait.

## 12. Facts drive progression and narrative

**Decision:** Completed gameplay outcomes produce typed facts, which are evaluated in the consequence phase. This includes defined unsuccessful outcomes such as a completed but unsuccessful hack attempt; canceled operations and rejected/unstarted actions do not publish completion facts. Progression and narrative are separate consumers of those facts.

**Rationale:** Facts describe occurrences, while durable progression/narrative state records their consequences. This keeps command handlers focused and authored content declarative.

**Consequences:** Do not create a generic event bus or persist an unbounded fact log. Facts expose only the payload needed by progression and narrative matching. Persist durable outcomes such as completed milestone IDs and read discoveries. Progression and narrative remain separate consumers of the same typed Facts and shared typed Condition model. Authored definitions remain in Content: narrative events and discoveries are stored separately in `narrative/events.json` and `narrative/discoveries.json`. Events are authoritative; do not provide embedded default events, and treat a missing referenced file as a load error. Content format changes require explicit, ordered migrations, following the save-game migration approach.

## 13. Persistence records processed game state

**Decision:** Save snapshots represent one consistent state and its processed simulation time. Infrastructure owns serialization/storage; Core owns the save use case and snapshot contract.

**Rationale:** Raw clock elapsed time may include work not yet processed by simulation. Mixing the two creates inconsistent restore points.

**Consequences:** Save/load must not persist unprocessed clock time as if it were applied game state. Validate content identity and save version before replacing active state. M3 does not persist or restore in-flight operations. M5 deliberately excludes active timed operations and running scripts; process-local tasks and execution state are never persisted. Add a separate future design item for operation progress restoration, script interactions and exactly-once completion/reward semantics.

## 14. Preserve the existing test and branch workflow

**Decision:** Keep test projects independently scoped, use a project-local `Infrastructure/` folder for shared test setup, and name tests `MethodName_StateUnderTest_ExpectedBehavior`. Use feature branches and require explicit approval before merging to master.

**Rationale:** This keeps tests discoverable and changes reviewable.

**Consequences:** Add tests at the layer that owns behavior, use deterministic time instead of wall-clock sleeps, and keep the main development branch protected by review.

## 15. Mailbox acceptance defines command cancellation

**Decision:** A submission's cancellation token is honored until the command is accepted by the bounded mailbox. Once accepted, the runtime owns execution and the caller awaits the eventual command result even if that token is subsequently canceled.

**Rationale:** Silently abandoning an accepted state transition would make caller cancellation ambiguous: the caller could believe an action stopped even though it later mutates the game. Timed-operation cancellation is a separate explicit gameplay operation and is handled by the game runtime.

**Consequences:** Cancellation before acceptance prevents enqueueing. Bounded-mailbox backpressure remains cancellable while waiting for capacity. Accepted commands are drained during orderly disposal. M3 timed operations add explicit operation/owner cancellation without changing this submission-acceptance rule.

## 16. Event subscribers are captured at publication

**Decision:** Each event is delivered only to observers subscribed when that event is published. Events are dispatched on a separate worker, in order, and observer callbacks never run on the game owner thread.

**Rationale:** New subscribers initialize from Current and must not receive events that were published before they subscribed. Slow observers must not block command execution.

**Consequences:** The initial event worker invokes observers sequentially. A slow observer can delay other observers on that worker, but not command processing. The event queue is unbounded so the game owner never waits for observer backpressure; event volume and subscriber behavior must be monitored before expanding the event stream.

## 17. Validate the scripting boundary with the first gameplay slice

**Decision:** After the first gameplay vertical slice, add a minimal C# scripting milestone exposing `HackAsync(hostname)` and `Print(message)` through ScriptApi. The terminal command and showcase script must invoke the same Core typed command and handler. Script submissions identify themselves as `Actor.Script(id)` and pass through the normal actor-policy pipeline.

**Rationale:** The first gameplay operation is the earliest useful point to verify that terminal and scripts are genuinely separate consumers of the same application API. Finding boundary problems here is less expensive than discovering them after the scripting API and gameplay surface have grown.

**Consequences:** Keep the initial script host and language surface deliberately small. Validate shared gameplay behavior, result/event publication, ScriptApi isolation and script/operation cancellation. Script-lifetime cancellation completes only after Core has processed cancellation of that actor's operations, and the same owner-scoped cancellation runs when a script ends for any reason. Do not introduce a second implementation of gameplay logic, expose mutable Domain state, or treat assembly separation as a security sandbox. Full language features, execution budgets, broader API coverage and additional scripted gameplay remain part of the later scripting milestone.



## 18. Publish dynamic game snapshots through a coalescing observer stream

**Decision:** Expose `IGame.Views` alongside `Current` and `Events`. The stream delivers immutable `GameDynamicView` snapshots asynchronously on a dedicated worker and coalesces intermediate snapshots when observers fall behind. It does not replay; consumers read `Current` for their initial state before subscribing.

**Rationale:** Presentation consumers need prompt state-change notifications without polling or receiving progress updates as gameplay events. A bounded latest-state stream prevents slow observers from creating an unbounded queue and never blocks the game owner.

**Consequences:** The terminal uses `Views` to project progress for operations owned by `Actor.Terminal`. While such an operation is active, terminal command input is read-only and Ctrl+C remains available for cancellation. Operations owned by scripts or other actors do not block terminal input.

## 19. Keep Core stream delivery explicit and use Reactive Extensions in Presentation

**Decision:** Keep the Core snapshot and event streams implemented with their dedicated channel-based workers and expose them through the standard .NET `IObservable<T>` contract. Use `System.Reactive` in `NullByte.Presentation` for consumer-side stream composition and scheduling. Do not add Rx to Core.

**Rationale:** The two Core streams intentionally have different delivery policies. `Views` is bounded and coalesces stale snapshots; `Events` is ordered and unbounded so events are not dropped. Both capture subscribers at publication, avoid replay, isolate observer failures and keep callbacks off the game owner thread. Rx operators are useful for combining and scheduling presentation updates, but Rx does not replace or automatically reproduce those Core delivery guarantees. Using Rx in Presentation is also an intentional learning objective for this project.

**Consequences:** Core owns stream mechanics and guarantees and remains independent of Reactive Extensions. Presentation may adapt .NET events to observables, compose streams with operators such as `Select`, `Merge` and `StartWith`, schedule UI updates with `ObserveOn`, and own subscription lifetimes with `CompositeDisposable`. CommunityToolkit.Mvvm continues to own view-model property notification. Tests must protect the custom Core stream semantics directly.


## 20. Own the active runtime through an explicit game session

**Decision:** The application composition root owns one `IGameSession`, implemented by `GameSession`. Long-lived consumers depend on this session boundary rather than retaining a singleton `IGame`, `IGameQueries` or `GameClock`. `Current` and `Queries` resolve from the same active runtime and change together. A replacement runtime is constructed and validated before `ReplaceAsync`; consumers are notified of the new runtime before the previous runtime is disposed.

**Rationale:** Loading a save replaces the complete runtime, not just its Domain state. Terminal dispatch, scripts, shell controls and presentation projections must all follow the same active runtime. Replacing only the DI registration would leave stale references and subscriptions.

**Consequences:** `IGameSession.Current` is the authoritative runtime for new commands; `IGameSession.Queries` is the matching read service. Consumers rebind to `Changed` when they hold subscriptions or controls tied to a specific runtime. Construction, migration or validation failure occurs before replacement and leaves the current runtime untouched. Session replacement disposes the previous runtime, interrupting its in-memory timed operations; those operations and running script execution state are not persisted in M5.

## 21. Keep application speed preference separate from saved game speed

**Decision:** The application setting is the preferred speed for a newly created game. A loaded save restores its own speed multiplier without changing that preference. An explicit user change in Settings applies to the active clock and updates the application preference.

**Rationale:** Game speed at the point of saving is part of session progress, while the preferred startup speed is an application preference. Loading a save should not silently change the default for future new games.

**Consequences:** Startup applies the application preference to the initial new session. Save restoration uses the multiplier stored in the save. Changing the Settings slider updates both the active session and the persisted application setting.

## 22. Use named manual save slots and a reserved autosave slot

**Decision:** Manual saves use unlimited named slots. A single reserved `autosave` slot is updated every five minutes while the application is running, once more during orderly shutdown, and restored automatically before the main window is shown on the next launch. If restoration fails, the existing autosave is preserved and automatic writes are disabled for that run. The autosave slot cannot be deleted or overwritten through the manual-save operation.

**Rationale:** Manual saves give players explicit control over checkpoints, while one predictable autosave slot provides regular recovery without generating an unbounded series of automatic files.

**Consequences:** The slot store performs staged writes before replacing a destination. The Settings page lists both manual and autosave slots, distinguishes the autosave, and protects it from deletion. Autosave failures are reported but do not stop subsequent scheduled attempts.

## 23. Exclude active timed operations from M5 saves

**Decision:** M5 persists durable world state and clock progress, but does not persist or restore active timed operations or running scripts.

**Rationale:** The current operation lifecycle is process-local and coupled to pending command/script execution. Persisting only part of that lifecycle could cause lost, duplicated or incorrectly rewarded actions after restoration.

**Consequences:** Session replacement or application shutdown interrupts active operations. Never serialize tasks, delegates, continuations or CLR script instances. Revisit this as a separate feature with explicit elapsed-progress, script/automation and exactly-once completion semantics.


## 24. Reject legacy saves with unknown content identity

**Decision:** A save whose content identity is missing or unknown cannot be restored into the current content set. Format migration preserves unknown identity rather than assigning the current content identity.

**Rationale:** A format migration can transform the serialized representation, but it cannot establish which authored content a historical save was created against. Assuming compatibility risks loading world state against incompatible server definitions or progression data.

**Consequences:** V1 saves are migrated with the explicit `legacy.unknown` identity and are rejected by `GameSaveRestorer`. Saves with a known identity continue to require an exact content ID and version match. Supporting selected historical content versions requires an explicit compatibility or content-migration policy; it must not be inferred from a missing identity.

## 25. Completion suggestions are applied only after explicit selection

**Decision:** Opening or cycling a multi-match completion list must not modify the terminal input. The highlighted suggestion remains pending until the player accepts it.

**Rationale:** Browsing suggestions is exploratory. Dismissing the list must not have an unintended editing side effect.

**Consequences:** Tab and Shift+Tab open or cycle the list and update only the highlighted index. Enter or double-click applies the highlighted suggestion. Escape dismisses the list and preserves the original input. A single unambiguous suggestion is still applied automatically without opening the list.


## 26. Model network discovery and navigation as player state

**Decision:** The Domain `Player` owns the explicitly configured home server, current server and discovered-server IDs. The authored network must identify exactly one home server; Core does not infer it from a hostname. Scanning discovers only the current server's immediate neighbours. Connecting requires a discovered server directly adjacent to the current location. Returning home uses the stored home-server ID.

**Rationale:** Discovery and location are player progression state, not intrinsic properties of the network topology. Keeping them on Player allows multiple players or save states to share the same authored network rules without conflating what exists with what a player knows.

**Consequences:** The `GetNetworkOverviewQuery` and `GetServerDetailsQuery` expose only discovered servers and discovered-to-discovered connections. The complete network is captured directly from authoritative `GameState` by the save projection, so persistence retains undiscovered content. The old terminal `network` listing is removed; the graphical map is a later Program. Timed analysis uses the existing operation lifecycle and a clearly named temporary two-second duration until balance formulas are ported; no analyze formula is introduced in this slice.

## 27. Keep the virtual file system in Domain and persist it as game state

**Decision:** Store virtual files and directories in a Domain-owned `VirtualFileSystem`, partitioned by immutable `ServerId`. Resolve player-entered hostnames in Core handlers and paths through Domain path and working-directory services. All gameplay file mutations run on the game owner thread through typed Core commands. Persist file contents, explicit directories, timestamps and the player's working directory in save format v5.

**Rationale:** The file system is reusable Domain state and must remain independent of terminal, narrative, scripting and host filesystem concerns. Owner-thread commands preserve the runtime's mutation and publication guarantees.

**Consequences:** Paths remain case-sensitive and use the Version0_8 256-character/eight-level limits. Server switches reset the working directory to root, as in the reference implementation. The v4-to-v5 migration supplies empty file/directory collections and root. M7.4 does not add editing, script features, capability checks, progression or narrative delivery.

## 28. WPF editor accesses the VFS through typed Core commands

**Decision:** The AvalonEdit workspace reads virtual files through typed `GetFileContentQuery` requests and writes them through typed Core commands submitted to the active `IGame`. The Domain `VirtualFileSystem` remains the only source of file contents; Presentation must not access `GameState` or the VFS directly.

**Rationale:** Terminal commands and the editor must observe the same per-server files, path rules and owner-thread serialization. A separate editor storage model would create synchronization and save/load problems.

**Consequences:** Editor queries resolve paths against the active server and working directory through immutable DTOs; editor write commands resolve and mutate paths on the game owner thread. An opened document retains its originating `IGame` instance, `ServerId` and last-observed file modification timestamp. Opening is discarded if the active session changes while the read is in flight. Saving the same path after replacing the game session, switching servers, or changing/deleting the file externally is rejected rather than redirected or overwritten. The version check and write are serialized on the game owner thread. Changing the path allows an explicit save-as on the active server. Editor-specific document state and AvalonEdit behavior remain in Presentation.
## 29. Content identity comes from the content manifest; content migrations are explicit

**Decision:** Infrastructure's singleton `ContentManifestProvider` reads and caches `Content/manifest.json`. It supplies the active content identity (`contentId`/`contentVersion`) through the Core port `IGameContentIdentityProvider` and resolves generic file entries such as `network`, `activities` and `balance`. All resolved paths must remain within the manifest directory. Core no longer hard-codes content identity or filenames. `GameSaveRestorer` accepts registered `IGameSaveMigration` implementations that upgrade a save one content version at a time. Without a registered path, a differing version is still rejected.

**Rationale:** The version a save is bound to belongs to the authored content, so bumping it must not require a Core change. An explicit, chained migration keeps compatibility a deliberate per-version decision instead of an inferred one (see decision 24).

**Consequences:** No migrations are registered yet, so behaviour is unchanged until content versions diverge. Saves with `legacy.unknown` identity stay rejected. A migration changes snapshot data only; the restorer stamps the target version.

## 30. Runtime faults and recoverable failures are reported distinctly

**Decision:** A faulted runtime ends the `Views` and `Events` streams with `OnError`; an orderly shutdown ends them with `OnCompleted`. Exceptions from timed-operation callbacks and from the facts processor are reported through `CommandExceptionObserver` and do not fault the runtime. If an operation's follow-up fails after its completion changed state, the owning command still receives that result.

**Rationale:** Observers could not tell a crash from a normal stop. Authored progression/narrative content failing, or a failing follow-up, should not end the session, and swallowing those exceptions silently lost the cause.

**Consequences:** A throwing facts processor drops the events it staged for that tick but the tick continues; state it already mutated is not rolled back (decision on transactional rollback is unchanged). Invalid facts (no identifier) and simulation failures still fault the runtime.

## 31. Operation cancellation is staged with the command

**Decision:** `CommandContext.CancelOperation` and `CancelOwnedOperations` report what would be canceled but apply the cancellation only if the command is not discarded.

**Rationale:** Events, facts and new operations were already staged; cancellation applied immediately, so a command that later failed had still cancelled the operation.

**Consequences:** A rejected or failed command cancels nothing. Cancellations take effect before the command's own new operations are registered.

## 32. Orderly shutdown rejects waiting commands instead of throwing

**Decision:** Commands still waiting when a game is disposed or replaced complete with a rejected `game-shutdown` result. Queries already accepted are drained where possible; queries that cannot be executed fault with `ObjectDisposedException`. Runtime faults fail all outstanding work with the original exception. Submissions to a disposed game still throw `ObjectDisposedException`.

**Rationale:** Replacing the session on a load is normal control flow, not an error; callers awaiting a hack should not need a try/catch to handle it.

**Consequences:** Terminal and script callers handle `CommandResultCodes.GameShutdown` like any other rejection. Query callers handle shutdown through task exceptions.

## 33. The random sequence is part of the save

**Decision:** Each game created by the default `GameFactory` owns a seeded `SeededRandomSource` (SplitMix64). Its state is saved in `GameSaveSnapshot.RandomState` and restored with the game. Saves written before this field existed load with `RandomState = null` and continue with a fresh sequence. A random source injected into `GameFactory` (for tests) is shared and is saved only if it implements `IPersistentRandomSource`.

**Rationale:** Without it, saving and reloading re-rolled hack outcomes, which made save-scumming a free reroll.

**Consequences:** Reloading a save reproduces the same outcomes for the same actions. The state is an optional JSON field, so no save format version bump was needed. The generator is not cryptographic.

## 34. The first event subscriber receives earlier events

**Decision:** The event stream keeps up to 1,024 events published before its first subscriber and delivers them to that subscriber. Later subscribers receive no replay (decision 8 still holds for them).

**Rationale:** A consumer subscribes after a game is created or restored, by which time the game thread is already running; events from the first ticks (for example narrative output) could be lost.

**Consequences:** Events beyond the limit published before anyone subscribes are dropped. `GameEventStream` publishing now takes a short lock; the view stream is unchanged.


## 35. Capture durable snapshots only on request

**Decision:** Durable save snapshots are captured through an explicit asynchronous request in the shared game mailbox. The owner thread projects authoritative `GameState` and the matching clock checkpoint at the publication boundary that completes the request. Ordinary simulation ticks publish only `GameDynamicView`; they do not enumerate the network or virtual file system to rebuild a save snapshot.

**Rationale:** Save data is substantially broader than the dynamic presentation state and is needed only when saving. Rebuilding it at the simulation frequency would preserve the expensive full-world traversal that the dynamic-view refactor is intended to remove.

**Consequences:** `IGameSaveSnapshotSource.CaptureSaveSnapshotAsync` is asynchronous. Cancellation before capture skips the request; once capture begins, the projection completes while the caller may cancel its wait. Capture failures fault the save request without stopping the game runtime. The durable snapshot format and its contents remain unchanged.

## 36. Activity pages refresh on a configuration-changed event

**Decision:** The runtime publishes `ActivityConfigurationChangedEvent` when the inputs of `GetActivityConfigurationQuery` and `GetSkillProgressQuery` change: a skill level, employment, or the work rank a player can take. `ActivityConfigurationWatcher` detects this by comparing a compact stamp after each publication and stages at most one event per tick. Activity pages reload only on that event, and read continuously changing values from the dynamic view (`ActivityProgressView.Reputation` joins `CrimeChance`).

**Rationale:** Polling re-queried the configuration every second even when nothing had changed. Experience, money and reputation change every tick and already belong in the dynamic view, while the configuration changes rarely.

**Consequences:** Reloads that are requested while a load is running are coalesced into one more load, so a change published mid-load is not lost. Every new input to the activity configuration queries must also be part of the watcher's stamp, or pages will not refresh when it changes. As decision 34 describes, the first event subscriber also receives earlier events; for the pages that only causes one extra reload.

## Autosave preferences

- Periodic autosave and automatic startup restoration/final shutdown saving are separate application preferences.
- Both preferences default to enabled to preserve behavior for existing installations.
- Disabling startup/shutdown handling skips both startup restoration and the final shutdown save, but does not disable periodic autosave.
- A failed enabled startup restore disables all automatic writes for the current run so the existing autosave and backup cannot be overwritten.


## 37. Apply autosave preferences immediately and report shutdown-save failures

**Decision:** Changes to periodic autosave and the shutdown-save preference apply immediately to the running application. The startup-restore preference is evaluated at the next application launch. Disabling periodic autosave stops future scheduled attempts without aborting an attempt already in progress. The shutdown-save preference is evaluated when orderly disposal begins. If the final save fails, the application reports the failure before closing. A failed startup restore continues to block all automatic writes for the remainder of that run.

**Rationale:** Preferences should describe the behavior the player can expect now, rather than silently requiring a restart. A failed final save is the last opportunity to tell the player that the most recent progress may not have been persisted.

**Consequences:** `AutosaveService` exposes a configuration control alongside status. Its final-save exception is retained separately from ordinary periodic failures so the application can report it after service disposal. No automatic save is attempted after a failed startup restore, even if the player changes settings later.

## Authored gameplay balance

**Decision:** Gameplay balance values are authored in `Content/balance.json`, referenced by the content manifest and loaded through `IBalanceConfigProvider`. The provider validates the content-owned definition and returns a Core-owned immutable DTO without referencing Domain; `GameFactory` maps it to Domain `BalanceConfig`, loads it once and shares the same immutable configuration across a session's formulas and simulation. Balance is content rather than application settings or save state. Balance edits advance the existing manifest `contentVersion`; no separate balance version, runtime reload or per-save balance snapshot is introduced.

**Consequences:** Production game composition must use the authored provider and must not silently fall back to embedded defaults. Tests may construct explicit `BalanceConfig` instances to isolate formulas and runtime behavior.

## 38. Report game-loop health as a periodic log message

**Decision:** When `GameRuntimeOptions.Logger` is set, the owner loop writes one message per reporting interval (default 5 seconds of real time) through `GameLoopHealthMonitor`. It reports steps simulated against steps due, step time (simulation plus publication) against the step duration, the share of real time the loop was busy, iterations that stopped at the step cap with a step still due, game time discarded at the backlog limit, and the mailbox peak, together with a status of Idle, Healthy, Behind (step cap reached or busy at least 80%) or Overloaded (game time was discarded). Idle and Healthy are written at trace level; Behind and Overloaded at warning level so they are visible without enabling trace.

**Rationale:** The loop already bounds catch-up and drops excess game time, which makes falling behind silent. A small, periodic summary shows whether the game keeps up without per-tick logging.

**Consequences:** Core references `Microsoft.Extensions.Logging.Abstractions`; the host decides which levels are visible. A sustained problem produces one warning per interval rather than one per tick. The monitor runs on the owner thread only, never throws into the loop and reads the clock once per interval. Thresholds are constants in the monitor rather than options until a need for tuning appears.


## Temporary M7.3 program unlocks

**Decision:** Implement M7 programs as a small, explicit ownership set on Player, with stable program IDs and direct checks in the port-opening and NUKE command handlers. Program definitions and placeholder capability IDs are authored in Content; Infrastructure validates and maps them into a Core-owned immutable catalog projection. Network Map Software gates the WPF Network Map page; Dark Web purchasing remains accessible independently.

**Rationale:** Programs are required for the M7 gameplay port, but the complete progression/capability engine is intentionally deferred to M8. This boundary must be easy to replace rather than becoming a parallel progression framework.

**Consequences:** Program ownership, supported/opened server ports and required port counts are durable Domain state. Save format v8 persists these values; older saves migrate with empty program ownership and no opened ports. The M7 direct program-ID checks must be replaced by evaluation of the authored capability IDs when the proper M8 capability engine is introduced.


## 39. Target server actions at the player's current server

**Decision:** The terminal `hack`, `nuke` and five port-opening commands (`brutessh`, `ftpcrack`, `relaysmtp`, `httpworm` and `sqlinject`) take no hostname argument. Their typed Core commands resolve the target from `Player.CurrentServerId` on the game owner thread. The script API's hack operation is likewise parameterless (`HackAsync()`) and targets the current server. Help output keeps the existing alphabetical command order and sizes its usage column to the longest registered usage string.

**Rationale:** These actions operate on the server the player is physically connected to in the network model; accepting a second hostname would allow the command target to diverge from the player's location. A dynamically sized usage column keeps help descriptions aligned as command syntax evolves.

**Consequences:** Attempts made without a current server are rejected. Hostname arguments are rejected by the terminal adapters. The earlier `HackAsync(hostname)` scripting decision is superseded; terminal and script callers share the same current-server `HackCommand`.

## 40. Cloud servers are ordinary flagged servers on an always-available page

**Decision:** Implement M7.7 cloud servers as ordinary Domain `Server` instances with an `IsCloudServer` flag, purchased/upgraded/renamed through Core commands and managed from an always-available workspace page, following the Botnet (M7.6) slice pattern rather than the legacy terminal/scripting/capability surfaces. Save format v9 persists the flag; prestige installation loses cloud servers because it starts from a fresh authored network.

**Rationale:** Reusing `Server` keeps discovery, connections, the virtual file system, save/restore and rename-by-identity semantics unchanged instead of introducing a parallel owned-server collection. Progression/capability gating was deferred at the M7.7 slice boundary; M8.2 subsequently gates the Cloud Servers workspace entry and typed actions using the authored cloud capabilities. Script RAM allocation did not exist at this slice, so the legacy `nb.Cloud` API and used-RAM reporting were deferred without blocking core ownership mechanics.

**Consequences:** The authored balance adds the five legacy cloud-server values under the existing content version (additive keys, as with earlier balance additions); older saves migrate existing servers to non-cloud. Terminal `cloud` commands, scripting access and network-map cloud markers remain future slices over the same Core commands.

## 41. Script server actions may target a discovered server by hostname, with threads

**Decision:** `HackCommand`, `GrowCommand`, `WeakenCommand`, `BackdoorCommand`, `NukeCommand` and `OpenServerPortCommand` accept an optional hostname and (for hack/grow/weaken) a thread count. A missing hostname targets the player's current server, preserving terminal behaviour; an explicit hostname must resolve to a discovered server or the command is rejected (`server-not-found` / `server-not-discovered`) before any mutation. Thread counts scale amount/growth/decrease, security change and experience through the existing Domain formulas/mechanics and are validated (`invalid-threads`) in the handler. This partially supersedes decision 39 for non-terminal actors: the terminal commands still take no hostname and always act on the current server, and `HackAsync()` remains parameterless-compatible. Port names cross the Core boundary as strings (`ssh`, `ftp`, …), matching the save snapshot representation, so the scripting host never needs Domain types.

**Rationale:** Scripts automate against chosen servers (the legacy `Version0_8` behaviour) while the manual terminal stays location-based. Requiring discovery keeps script targeting consistent with query visibility rules. Thread counts were already supported by Domain formulas; only the Core plumbing and validation were missing.

**Consequences:** `ServerTargetResolver` centralizes resolution for all six handlers. An empty script hostname meant the current server in Slice 1; since Slice 2 it means the process host server (DEC43). Capability gating was outside the scope of this M9 slice when it was introduced; M8.2 subsequently added authored capability checks to the relevant ScriptApi actions and queries.

## 42. Script compilation is analyzed for RAM cost and host access

**Decision:** The scripting compiler runs two semantic analyses over the generated script before emission. `ScriptRamAnalyzer` computes a static RAM cost (1.6 GB base plus the `[RamCost]` attribute of every distinct ScriptApi method invoked; the attribute lives in ScriptApi). `ScriptSecurityAnalyzer` rejects references to host internals and other banned namespaces/types/members (NB1007), synchronous blocking waits (NB1008), and loops that can run without yielding to the game (NB1009, a syntactic judgement, not a termination proof). Diagnostics are structured (`ScriptDiagnostic` with player-source positions) and exposed on `ScriptCompilationException`. Slice 1 calculates RAM cost but does not yet allocate or enforce it; per-server allocation tracking arrives with the process model. Assembly separation and these checks remain guardrails, not a security sandbox.

**Rationale:** The legacy analyzer behaviours are worth keeping (better diagnostics than raw compiler errors for host APIs reachable through the small reference allow-list), while allocation/persistence need the process model first.

**Consequences:** `NullByte.Scripting.Tests` is a friend of Core (for query handlers in integration tests) and of Scripting (for compiler tests). CPU-bound script code still cannot be forcibly interrupted; only cooperative cancellation plus the loop check mitigate runaway scripts.

## 43. Script processes run on a host server with in-memory RAM reservations

**Decision:** A launched script process has a host server (the server whose virtual file holds the script), a PID, args (exposed to script code as `args`), a thread count and a total RAM reservation (static cost × threads). Launch requires the host to be discovered and rooted and the reservation to fit the host's `RamGb` minus reservations of running processes; reservations are tracked only in the scripting host's process table and released when a process leaves Running. An empty script hostname defaults to the host server (showcase/source runs have no host and keep the Slice 1 current-server default); launch threads are a minimum for timed server actions, which scripts may raise per call. Killing a process (or replacing the game session) cancels its token, which submits owner-scoped operation cancellation through Core exactly as script-lifetime cancellation does for showcase runs. Processes are deliberately not persisted as execution state: a running script's locals are never serialized. (Amended by ## 48: saves now keep a launch record per running process and a load starts those scripts anew.)

**Rationale:** This restores the legacy host/RAM process model where it matters for gameplay (where scripts run, what they cost, how they are stopped) without a Domain `UsedRam` field, a save-format bump or restart-on-load semantics that Slice 2 does not need. In-memory reservations keep Domain unchanged and make `free`/`GetServerUsedRam` consistent within a session.

**Consequences:** The terminal reaches the process model through the Core-owned `IScriptLauncher` port (implemented by `NullByte.Scripting`, with a null implementation when no host is composed; Presentation wires process output/failures into the terminal transcript). `nb.RunAsync` targets the caller's host and `nb.ExecAsync` a named host, both returning 0 when a start fails. `#include` files are read from the host server through queries at compile time and count fully in RAM/security analysis.

## 44. Script sub-APIs adapt existing queries/commands; targeted file operations take an explicit server

**Decision:** Slice 3 adds `nb.Player`, `nb.Files`, `nb.Botnet`, `nb.Cloud`, `nb.Activities`, `nb.Factions` and `nb.Augmentations` as ScriptApi sub-interfaces whose adapters reuse the existing typed queries and commands (no script-only gameplay logic). Money is `decimal` and identifiers are catalogue ids (matched case-insensitively against ids and display names). File operations on an explicit server use the new `ServerFileCommand` (root-relative paths; discovered servers only; structured rejection codes), because `FileOperationCommand` and the editor command resolve against the connected server's working directory. Documented deviations from legacy shapes, all forced by the new runtime's views: cloud upgrades are next-tier only (no arbitrary target tier, and `GetServerCostAsync` throws `invalid-ram-tier` for unsupported tiers while purchases report failure in their result); `CrimeAsync` starts a one-shot background crime and polls `GetActivityStateQuery` to resolution (money from the activity, per-skill XP from dynamic-view deltas); activity status omits per-skill/reputation-gained fields the runtime does not track per activity; faction joining/work and augmentation buying/installing stay out of scripts (legacy parity).

**Rationale:** Sub-APIs should be thin adapters over the one authoritative command/query surface. A targeted file command is the smallest Core addition that lets scripts address their host/another discovered server without weakening the connected-server working-directory rules for terminal/editor paths.

**Consequences:** `WorkCareerView` gained `RankCount` and `FactionStandingView` gained `Enemies` for complete job/faction DTOs. Bool-style sub-API results (botnet/cloud purchases, activity starts, crime outcomes) report expected failures in their result instead of throwing; getters and inspectors throw `ScriptApiException` with stable codes for unknown names/servers (cloud getters are the exception: they return null for unknown hostnames). Botnet/cloud/activity failure results carry the stable rejection `Code`. Script-facing reads are capability-gated at the adapter boundary, while mutations are submitted as `Actor.Script` and checked by `CapabilityActorPolicy`; methods sharing a broad query use the relevant operation-specific capability. Cloud server `UsedRam` is reported as zero unless `scripts.inspect` is available, even when `cloud.inspect` permits listing cloud servers.

## 45. Production games deny scripts a small command deny-list through central actor policy

**Decision:** `GameFactory` composes production games with `ScriptRestrictedActorPolicy` instead of `AllowAllActorPolicy`. For `Actor.Script` only, it rejects (`script-command-forbidden`, handler never invoked): `AddPlayerMoneyCommand` (debug panel), `PurchaseProgramCommand` (Dark Web UI), `PurchaseAugmentationCommand`, `JoinFactionCommand`, `StartFactionWorkCommand`, `EvaluateFactionInvitationsCommand`, and the connected-server `FileOperationCommand`/`EditorFileCommand` (scripts use targeted `ServerFileCommand` instead). Terminal, UI and System actors are unaffected. `AllowAllActorPolicy` remains available for tests and other explicit compositions. No rate limiting is added here. Capability gating was deferred when this M9 deny-list was introduced and was subsequently implemented by M8.2 (see Decision 51). CPU-bound scripts remain cooperatively cancelled only (plus the compiler loop check).

**Rationale:** Decision 6 anticipated concrete restrictions landing in the central policy once gameplay existed. A deny-list for UI/debug-only commands closes the obvious script escapes (free money, purchases/installation flows reserved for the player) without forbidding the gameplay commands scripts legitimately automate.

**Consequences:** A script submitting a forbidden command directly through Core (future API additions) receives a structured rejection rather than a handler execution; the current ScriptApi exposes no such calls. Tests that construct `Game` directly keep choosing their policy explicitly.

## 46. Post-review corrections: diagnostics, RAM completeness, process lifecycle

**Decision:** A full review of the four M9 slices (PR #216) produced corrections implemented on `fix/m9-review-fixes`: security diagnostics map to the player's file/line (including declarations via `#line` mapping); the RAM analyzer counts method-group references and dedupes overloads by method name; `Print(string)` is removed so `nb.Print(null)` prints an empty line through the single `Print(object?)`; process state transitions are gated in the process manager, RAM is held until a killed process actually unwinds, finished processes are removed immediately (no collectible-context pinning), and a start that races session replacement fails instead of launching on the disposed game; port names parse through an explicit whitelist (numeric/composite strings are `unknown-port`); `ServerFileCommand` Copy pre-validates all destination paths before writing any (overwrite semantics documented); thread counts are capped at 1024 in Core handlers and whitespace hostnames are rejected rather than treated as current; `WorkAsync` submits the resolved career id, botnet upgrade-cost getters return null for missing nodes as documented, `Player.GetSkillLevelAsync` is removed in favour of `Activities.GetSkillLevelAsync`, faction/augmentation DTO name fields are renamed to `Id`, and cloud used-RAM is keyed by server identity (rename-safe).

**Rationale:** These were the review's majors (diagnostics quality, RAM-economy bypasses, process-state races, and contract mismatches); none required redesign, but several (method-group RAM bypass, wrong-port parsing, copy-after-mutation) were correctness issues in the new code.

**Consequences:** Script authors lose the `Print(string)` overload (strings bind to `Print(object?)`) and duplicate skill-level API. `IScriptLauncher` implementations must additionally provide `GetUsedRam(Guid)`. The flaky kill-cancellation test now waits for operations to drain, matching the asynchronous Core cancellation path.

## 47. Focused activities are a blocking dialog; background activities live in stats

**Decision:** Presentation represents the global activity's attention mode directly: while the published `GameDynamicView` reports an activity that is active and focused, a single blocking MahApps dialog (Stop and Background only, Escape equivalent to Background, matrix-rain backdrop over a dimmed shell) is shown bound live to `ActiveActivityViewModel`; the game loop keeps ticking behind it. The dialog closes automatically when the activity stops, completes, enters background mode, the session is replaced, or the view model is disposed. A background activity shows only in the stats area (name heading, Focus button, live details as a tooltip), and Focus submits the existing `SetActivityModeCommand(Focused)` so the resulting view reopens the dialog through the same single lifecycle owner. No Core or Domain activity semantics change; scripts and save restoration already start or restore activities in background mode and therefore never open the dialog unprompted.

**Rationale:** Focused versus background is already the authoritative attention state in the dynamic view, so deriving dialog visibility from it keeps one source of truth for every actor (pages, stats, terminal, scripts) instead of scattering show/hide calls across pages. A MahApps custom dialog matches the existing system-dialog hosting and input blocking without a second window lifecycle.

**Consequences:** The workspace-wide activity bar is removed. The dialog is live-bound rather than a static `IUserDialogService` message, so `IActiveActivityDialogService` owns its serialized show/hide lifecycle. A rejected Stop/Background command leaves the dialog open with the rejection shown as its status.

## 48. Running scripts restart from launch records with process-local persisted storage

**Decision:** A save keeps one launch record per persistable running script process in the optional `scriptProcesses` field: host server identity, file name, arguments, thread count, stable storage ID and the contents of that process's `nb.Storage` dictionary. The ID is retained as process identity; restoration rebuilds the dictionary from the saved contents. Loading replaces the session and then starts the recorded scripts anew, from the top and in their original start order, as new processes with new PIDs; RAM is reserved again at launch and each process's storage dictionary is recreated from its saved contents while retaining its storage ID. No execution state is persisted: locals, pending operations, PIDs and RAM reservations are recreated. A process that a still-running script launched is not saved, because restarting that ancestor launches it again; each process remembers all ancestor PIDs, including ancestors that have already finished. A child whose launchers have all finished is saved independently. New games and prestige installation start without scripts. A record that cannot be restarted (file deleted or no longer compiling, server gone, no root access, or insufficient RAM) is skipped and reported in the terminal transcript; it never fails the load.

Each process owns a case-sensitive `IDictionary<string, object?>` storage dictionary that lives and dies with that process. Values are normalized and deep-cloned on insertion and retrieval. Supported values are null, string, bool, `int`, `long`, finite `double`, and nested lists and string-keyed dictionaries of those values. Smaller integral types are normalized to `int`; `uint` values above `int.MaxValue` and `ulong` values up to `long.MaxValue` are normalized to `long`; `float`, `double` and `decimal` are normalized to `double`, including integral reals such as `2.0`. The numeric kind is preserved across save/load: `int` reads back as `int`, `long` as `long`, and real values as `double`. This is necessary because C# unboxing casts require the stored runtime type to match exactly.

Null or empty keys, non-finite numbers, nesting deeper than 32, cyclic structures, `ulong` values above `long.MaxValue`, non-string dictionary keys and unsupported value types are rejected with `ScriptApiException` (`invalid-storage-key` / `invalid-storage-value`). Showcase/source runs (`ScriptHost`) receive throwaway in-memory storage that is never persisted. Accessing `nb.Storage` costs 0.1 GB of static RAM (`RamCost` also applies to properties).

**Rationale:** The legacy game restarted running scripts on load, and without that every restart silently stops player automation. Persisting launch instructions preserves that behavior without serializing tasks, continuations or in-flight operation state. Process-local storage lets automation retain explicit progress and configuration across those restarts while keeping separate instances of the same script isolated. Tagged persisted values distinguish `int32`, `int64` and real numbers because raw JSON numbers cannot preserve the distinction required by C# unboxing casts. Deep-copy snapshots under lock make autosaves safe while scripts continue running.

**Consequences:** The save snapshot carries `GameSaveScriptProcessSnapshot` records and a Core-owned `PersistedScriptValue` hierarchy (Null/Bool/Int32/Int64/Real/Text/List/Map); Infrastructure maps these to tagged JSON objects marked with `$storageValue` and carrying a `kind` discriminator. The storage and storage-ID fields are optional, so the save format remains version 9: older saves load with empty storage and an empty storage ID (a fresh ID is minted on restart), while newer saves loaded by an older build ignore the optional fields. Bare JSON values from the interim untagged representation remain accepted for compatibility; tagged values with missing or invalid payloads are rejected as malformed saves. A raw legacy map may contain a user key named `kind` (including values that match reserved kind names) and is still read as a map because only objects carrying the explicit `$storageValue` marker are treated as tagged values.

A process that finishes, is killed, or fails to restart loses its storage. A child whose ancestor is still running is not saved and is relaunched by its restarted ancestor with fresh storage; a child whose launchers have all finished is saved with its own storage. Restart waits a bounded time for previous-session processes to release RAM and abandons remaining records if the session is replaced again. Each restart attempt is reported through `ProcessRestartAttempted`, which Presentation prints into the terminal transcript. A script that relies on running exactly once per session runs again from the top after reload, as in the legacy game. There is no entry-count or total-size cap in this first version beyond the depth limit; adding one remains future work.

## 49. The showcase source runner is removed; file-based processes are the only script path

**Decision:** The debug panel's showcase script and its supporting infrastructure are removed: the SHOWCASE SCRIPT card and Run/Cancel commands in `DebugViewModel`, the `IScriptHost`/`ScriptHost` production types and `ScriptCompilationException`, and their DI registration. The only way to run player scripts is now launching a virtual file through `IScriptLauncher`/`ScriptService` (terminal `run`, editor Run Script, `nb.RunAsync`/`ExecAsync`), which is also the path with host/RAM/thread semantics. Scripting tests that exercised inline source keep a test-only source runner (`SourceScriptHost` in `NullByte.Scripting.Tests/Infrastructure`, using the internals-visible compiler/runner/adapter) so source-level behavior remains covered without shipping the runner.

**Rationale:** The showcase was a temporary M4 vertical-slice aid (run one hardcoded hack from the debug panel). With the process model, the builtin editor and terminal `run`, it duplicates the real launch path with different semantics (no file, no host, no RAM reservation, current-server default) and two entry points to maintain.

**Consequences:** `DebugViewModel` no longer depends on scripting or the terminal session. Decisions 41/43 keep their historical showcase references; the current-server default for host-less runs no longer exists because every run has a host file. Structured diagnostics from this era (`ScriptDiagnosticInfo` on launcher results) are unaffected.

## 50. The first resolved hack in a new run is guaranteed to succeed

**Decision:** The first valid hack operation that reaches resolution in a new progression run succeeds regardless of the calculated chance. The guarantee applies to Tutorial and Freeplay. It is consumed only when the operation resolves: rejected commands and cancelled operations do not consume it. The normal random roll is still performed so the guarantee does not shift the random sequence used by later gameplay. The successful attempt follows the normal success path, including money transfer, security changes and experience. Starting a new progression run resets the guarantee.

The guarantee is persisted with progression state. Saves that do not contain the field are treated as having already consumed it, so loading an existing game does not grant an unexpected success.

**Rationale:** A string of early random failures can prevent the tutorial's first-hack milestone from unlocking filesystem access, obscuring the progression path before the player has had a chance to learn it.

**Consequences:** New games receive one guaranteed resolved success; subsequent hacks use the normal chance calculation. The guarantee is a run-scoped progression rule rather than a special case for a particular server.


## 51. Capability enforcement is composed at command and ScriptApi boundaries

**Decision:** Production games compose `CapabilityActorPolicy` around `ScriptRestrictedActorPolicy`. The capability policy maps typed gameplay commands to stable capability IDs and evaluates them against the authoritative `GameState` before handlers run. It applies to Terminal, WPF and Script actors, preserves the existing script-only deny-list, and leaves System actors unrestricted for internal work. Freeplay remains unrestricted for every authored capability. A mapped command fails closed when its capability definition or availability projection is missing; tests and explicit compositions that need allowed operations must supply the relevant capability definitions or deliberately use an unrestricted policy. ScriptApi read-only queries and direct process-launcher operations are authorized in `ScriptApiAdapter`, because `IGameQueries` and `IScriptLauncher` remain actor-neutral and direct launcher calls do not pass through `IGame.SubmitAsync`; unmapped ScriptApi query types are rejected. The prestige installation flow is not a typed gameplay command, so the Augmentations WPF page gates it directly on `prestige.install`.

**Rationale:** Capability checks belong at the application authorization boundary, not in gameplay handlers. This keeps command handlers reusable while ensuring every player-facing actor is subject to the same progression rules. The query adapter is the narrowest boundary for script reads without changing the general query contract or all presentation query callers.

**Consequences:** Capability definitions and unlock grants must be authored before a new gameplay surface is exposed in Tutorial mode. The Core journal-guide query projects 15 capability-filtered entries from the same capability availability source, splitting script execution, process inspection and process control so it does not advertise locked commands. WPF journal presentation remains M8.5. Freeplay grants every authored capability; tests that exercise the production capability policy provide explicit capability definitions.

## 52. Journal is a Briefing Path in the workspace centre pane

**Decision:** The WPF journal (M8.5) uses the "Briefing Path" presentation: the newest unlocked guide is the hero briefing in the centre pane, earlier guides follow as an expandable progression path, and locked guides are never rendered. Centre-pane header tabs (`TERMINAL` | `JOURNAL`) own the swap, with the `journal` terminal word intercepted in Presentation as navigation (echoed into the transcript, never submitted to the game command pipeline); no left-menu item is added. The journal tab is hidden until the `host.controls` capability is available (the first-`status` milestone in Tutorial; immediately in Freeplay), and the terminal word is ignored while hidden. `JournalGuideEntry` additionally carries `UnlockedByMilestoneName` (first granting milestone in catalog order, `null` when none) and `PathOrder` (entries ordered by granting milestone index, then authored order), derived by the Core query handler from the milestone catalog. Hero selection is "newest unlocked" (highest `PathOrder`), which needs no read-state; node states are `NEW`/`UNLOCKED`, never "complete". In Freeplay there is no next step: the hero is a plain all-guides card. The pulsing tab dot tracks a Presentation-side seen-newest-guide marker, reset per game session.

**Rationale:** Guidance-first presentation matches the derived-view nature of the guide (M8 §6.6): one current briefing answers "what now?" without scanning a list, while the path makes unlock order legible. Ordering by granting milestone—not authored array order—keeps the path truthful (e.g. SYSTEM CHANNEL unlocks at the first script, long before Cloud Servers and Factions).

**Consequences:** The journal view model re-queries only when the available-capability signature changes. Adding a guide entry requires its capability to have a granting milestone (or an initial/condition grant) for a meaningful path position; entries without one sort first in authored order.

## 53. Save migration and prestige preserve explicit progression semantics

**Decision:** Serialized save-format migrations are ordered and versioned independently from authored content-version migrations. Save format v12 migrates an existing backdoor into `tutorial.expansion.first-backdoor` only for Tutorial saves; pre-M8 saves still migrate to Freeplay and never receive Tutorial milestones. Prestige creates its fresh baseline in the active save's progression mode, resets run-scoped progression (including the run ID and completed milestones), and applies the existing permanent carry-over rules for augmentations, programs, home files/directories, favor, completed dialogue history and permanent narrative delivery state. Restored narrative pending deliveries are ordered by their persisted sequence, and duplicate sequence numbers are invalid.

**Rationale:** Existing players must not lose access to the first-backdoor progression unlock when upgrading, and prestige must not silently change the rules of the current game mode. Durable delivery ordering must remain deterministic after a restart.

**Consequences:** Save format v12 adds a deterministic v11-to-v12 migration. Current-format serialization requires a persisted progression run ID. Before replacing the active runtime, production restore validates purchased programs, completed milestones, faction and augmentation references, dialogue history and pending narrative event/discovery references against the active catalogs. The serializer remains a single current DTO with ordered migrations rather than maintaining a DTO per historical version. Content migrations are registered only when an authored content upgrade needs a real state transformation; no-op migrations are not used to bypass content-identity validation.

## 54. Vocabulary programme executed: one meaning per suffix, no serialized renames

**Decision:** The phase-2 rename programme specified in `REFACTORING_SPECIFICATION.md` §10 is complete, executed on `refactor/vocabulary` as rename Batches 1–7 plus the §10.8 file-organisation splits, following the checkpoint decisions (D/C/S/K/R/I/P/O) recorded there. The settled vocabulary is now in effect: Domain runtime static data uses bare concept names (`Course`, `Faction`, `Augmentation`, …) with `EmploymentState` and `AugmentationEffectKind`, and `DomainAssemblyMarker` sits in `NullByte.Domain`; Content file roots keep `*ContentDefinition` while items are bare `*Definition` (the `BalanceConfigContentDefinition` exception stays, since its keys are Core property names), and every validation error is `(Code, Path, Message)`; Core keeps the pipeline `ICommand`/`CommandContext` while terminal execution types are the `Routine` family, `*Definition` is the one Core DTO suffix (former `*Entry` DTOs renamed), `Gameplay` is split into the `ServerActions`/`Networking`/`Activities`/`Botnet`/`CloudServers`/`Progression`/`Catalogs` area namespaces, and `FactPayloadFilter` lives in `Conditions`; ScriptApi bool-style results are unified as `Script<Area>ActionResult` with `Message`, and server-action results name the server `Hostname`; Scripting's include pipeline carries the `Script` prefix (`ScriptInclude*`); Infrastructure DTOs are `GameSave*Dto` under the flattened `NullByte.Infrastructure.Persistence` namespace; Presentation marks navigated pages with `Page`, aligns the Activities folder and namespace on both trees, and puts `App` in `NullByte.Presentation` and `MatrixRain*` in `NullByte.Views.Startup`. File organisation follows rule 6: filename-mismatched and oversized multi-type files were split one type per file (Domain activity/progression definitions and state, `ActivityQueries`, the terminal routine files, `ScriptProgressionApi`, `CoursePageViewModel`), while sanctioned DTO banks, polymorphic hierarchies, tiny companions and view-model/item banks stay grouped. No batch renamed a serialized name: save JSON keys and DTO property names, content JSON keys, fact-ID strings, `ScriptApiException.Code` values and the augmentation effect keys parsed from content are all unchanged, and the save format was not bumped.

**Rationale:** The audit found the same suffix meaning different things per layer (`*Definition` in three layers, two `ICommand`s in one project, `SaveGame*`/`GameSave*` word order split). Settling one meaning per suffix per layer — with namespaces carrying the layer distinction — makes names predictable across the solution while the persisted and authored vocabularies remain frozen.

**Consequences:** The only intended breakage is player scripts (Batch 4): scripts naming `ScriptBotnetPurchaseResult`, or reading `FailureMessage` on botnet/cloud action results or `TargetHostname` on hack/grow/weaken/backdoor/nuke results, must be updated (release-noted in that batch's commit). `REFACTORING_SPECIFICATION.md` is now a historical record (status marked complete); its per-section inventories describe the pre-refactoring baseline. The §12 documentation consolidation remains a separate pending docs-only batch (DOC-4) and is not part of this close-out.

## 55. Network map is one combined full-window page; graph rendering uses read-only Nodify

**Decision:** Rebuild the program-gated network map as one page/view model with two toggleable surfaces (tactical graph and recon list) sharing search, selection and the inspector, per `NETWORK_MAP_SPECIFICATION.md`. Host it as a temporary full-window shell page (Editor/System dialogue pattern: workspace menu raises `NetworkMapRequested`, `ShellViewModel` suspends the workspace, top-bar Back returns) instead of an embedded workspace pane. Render the graph with the Nodify WPF library (7.3.0) in read-only gesture mode (pan/zoom/FIT/minimap, no node or connection editing); the view model still owns the barycentre layered layout, stable ranks, unreachable tray, derivations and Connect eligibility, and Nodify colour keys are defined in the NullByte Dark/Light dictionaries. No Core, Domain, Content, ScriptApi, Scripting or Infrastructure contracts changed; all derived data comes from the existing `GetNetworkOverviewQuery` DTOs.

**Rationale:** The graph surface needs pan/zoom-at-cursor, fit/centre camera work, curved edge-to-edge links and a minimap — exactly Nodify's viewport engine — while the game's layout semantics (home-BFS layers, stable ordering, tray) and single-selection model are application logic that must stay in the view model. One page/VM keeps selection, search and inspector state across the toggle, which is the main benefit of the combined design; a full-window page gives the graph the room the embedded workspace pane lacked.

**Consequences:** Presentation gains one dependency-free MIT NuGet package (like MahApps/AvalonEdit precedents); architecture boundaries are unchanged. Node editing gestures are unbound via a per-editor `EditorGestures` instance, and keyboard selection follows graph adjacency (view-handled) rather than Nodify's spatial navigation. Connect eligibility mirrors `ConnectCommandHandler` exactly, including direct connection to any discovered backdoored server.


## 56. Script API operational methods are grouped by responsibility

**Decision:** Move server actions and inspectors from the root `IScriptApi` to `IScriptServerApi` exposed as `nb.Server`; move `ScanAsync` and `ConnectAsync` to `IScriptNetworkApi` exposed as `nb.Network`; and move script launching, inspection and control methods to `IScriptProcessApi` exposed as `nb.Process`. The root API retains the existing feature sub-APIs, `Storage`, `Print` and `SleepAsync`. The new interfaces retain the existing method names, signatures, default arguments and `[RamCost]` values. `ConnectAsync` requires the `network.connect` capability and delegates to the existing `ConnectCommand`, returning the connected hostname in `ScriptConnectResult`. Implementations continue to route through the shared `ScriptApiAdapter`, preserving command/query authorization, hostname defaults, cancellation and result semantics.

**Rationale:** Server operations, network discovery and process lifecycle are distinct areas with different capability requirements and natural growth paths. Keeping them at the root makes the global `nb` object harder to navigate and encourages unrelated methods to accumulate together.

**Consequences:** Player scripts must update calls: server methods become `nb.Server.<method>`, `ScanAsync` and `ConnectAsync` become `nb.Network.ScanAsync` and `nb.Network.ConnectAsync`, and process methods become `nb.Process.<method>`. No save format, persisted process record or content identity changes. RAM costs remain attached to the methods; accessing a sub-API property itself has no additional RAM cost.


## 57. External integration requests use a distinct, restricted actor kind

**Decision:** Add `ActorKind.Integration` with a required stable actor ID identifying the external client/session, rather than introducing a VS Code-specific actor kind. Production command policy explicitly restricts integration actors to editor file operations, layered with the existing capability policy. A script launched by an integration request retains `ActorKind.Script` as its execution identity; the integration actor identifies the initiating client and may be retained as process attribution where supported.

**Rationale:** External clients are a distinct trust boundary from the in-game UI, terminal and player scripts. A dedicated actor kind enables explicit authorization and auditing while remaining reusable by future integrations.

**Consequences:** New integration command surfaces must be explicitly added to the integration policy and tested; they must not inherit UI permissions by default. Existing actor-kind numeric values remain unchanged by appending the new kind.


## 58. External integration starts stopped and is controlled at runtime

**Decision:** The external integration host starts in the stopped state by default. Automatic startup is opt-in through the "Start integration when NullByte launches" setting, which is off by default; without it the host is not automatically started with the game. Users can also start, stop and restart the host from the in-game Settings screen while the game session remains active.

**Rationale:** External access should be opt-in for each running game session, with an explicit user-controlled security boundary. The startup setting lets a player who regularly uses an external editor grant that consent once; keeping the default off preserves per-session opt-in. Keeping the host independent of the game lifecycle also allows it to be restarted without interrupting gameplay.

**Consequences:** By default, application startup does not bind a local port or publish a discovery document. When the startup setting is enabled, the application starts the host through `IExternalIntegrationHost.StartAsync`; a start failure is traced but does not prevent the application from launching. Application shutdown still disposes the host and performs cleanup if it was started. The Settings control reports the current lifecycle state.

## 59. Script launch arguments are exposed through nb.Args

**Decision:** Expose the arguments supplied to a script process as `IReadOnlyList<string> Args` on the public `IScriptApi`, accessed as `nb.Args`. The scripting host copies the process launch arguments into a read-only collection when constructing the API adapter. Scripts without arguments receive an empty list. The existing generated entry point and runner argument parameter remain unchanged; `nb.Args` is the supported public access path.

**Rationale:** The process model already carries arguments through terminal, VS Code, child-process launches and save/restart records. Exposing them on the API restores the practical functionality available in the legacy scripting runtime without adding another argument transport or changing the compiler entry point.

**Consequences:** Scripts can use `nb.Args[index]`, `nb.Args.Count` and normal LINQ operations. Arguments remain ordered strings, including empty strings and strings containing spaces. The collection cannot be mutated through the public API. The property has no additional static RAM cost and does not change save compatibility or the external integration protocol.

## 60. External integration script runs require the player to be connected to the target server

**Decision:** An external integration may start a script only on the server currently selected by the player's active game connection. The IntegrationScriptRunCommandHandler validates the target against GameState.Player.CurrentServerId before checking the script file and authorizing process creation. Discovery alone is not sufficient. The restriction applies to integration script-run requests; it does not restrict editor file operations or language-service requests against other discovered servers, and it does not change terminal or in-game script execution.

**Rationale:** External integrations must not provide a way to execute scripts on remote servers that the player has discovered but has not connected to. This mirrors the in-game connection requirement and keeps the rule enforced by authoritative game state rather than relying on extension-side checks.

**Consequences:** Application startup does not bind a local port or publish a discovery document. Application shutdown still disposes the host and performs cleanup if it was started. The Settings control reports the current lifecycle state.

## 59. Script launch arguments are exposed through nb.Args

**Decision:** Expose the arguments supplied to a script process as `IReadOnlyList<string> Args` on the public `IScriptApi`, accessed as `nb.Args`. The scripting host copies the process launch arguments into a read-only collection when constructing the API adapter. Scripts without arguments receive an empty list. The existing generated entry point and runner argument parameter remain unchanged; `nb.Args` is the supported public access path.

**Rationale:** The process model already carries arguments through terminal, VS Code, child-process launches and save/restart records. Exposing them on the API restores the practical functionality available in the legacy scripting runtime without adding another argument transport or changing the compiler entry point.

**Consequences:** Scripts can use `nb.Args[index]`, `nb.Args.Count` and normal LINQ operations. Arguments remain ordered strings, including empty strings and strings containing spaces. The collection cannot be mutated through the public API. The property has no additional static RAM cost and does not change save compatibility or the external integration protocol.

## 60. External integration script runs require the player to be connected to the target server

**Decision:** An external integration may start a script only on the server currently selected by the player's active game connection. The IntegrationScriptRunCommandHandler validates the target against GameState.Player.CurrentServerId before checking the script file and authorizing process creation. Discovery alone is not sufficient. The restriction applies to integration script-run requests; it does not restrict editor file operations or language-service requests against other discovered servers, and it does not change terminal or in-game script execution.

**Rationale:** External integrations must not provide a way to execute scripts on remote servers that the player has discovered but has not connected to. This mirrors the in-game connection requirement and keeps the rule enforced by authoritative game state rather than relying on extension-side checks.

**Consequences:** A request targeting a discovered but non-current server is rejected with script-run-not-connected and no process is launched. The integration may still browse and edit files on discovered servers as before. IntegrationRestrictedActorPolicy remains focused on actor-level command authorization; connection state is validated by the script-run command handler.

## 61. Expose stable view and event streams on the game session

**Decision:** `IGameSession` exposes `Views` and `Events`, which follow whichever game is active. A subscriber attaches to the current game's stream and is moved to the replacement game's stream when the session replaces its game; when it moves, `Views` first emits the new game's current view. Nothing is replayed on the initial subscription, and completion of one game's stream is not forwarded. The implementation lives in Core and uses only BCL types (decision 19). Workspace pages share `GamePageViewModelBase`, which subscribes to these streams once per activation and calls `OnGameBound` when the page activates or the game is replaced; `ActivityPageViewModelBase` derives from it.

**Rationale:** About seventeen consumers repeated the same resubscribe-on-`Changed`, dispose and stale-game checks. Each copy was a place where a replacement could leave a page attached to a disposed game.

**Consequences:** Pages no longer subscribe to `IGame.Views` directly or handle `Changed` themselves; they override `OnGameBound` only to load or reset state tied to one game. `Changed` remains for state that belongs to a specific runtime. `BotnetPageViewModel` is migrated; the remaining pages and the Core-side consumers (`RoutineDispatcher`, `TerminalSession`, `ScriptService`, `ExternalIntegrationApplication`) still use their own subscription handling and migrate one at a time.
