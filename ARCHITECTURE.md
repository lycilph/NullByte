# NullByte Architecture

## Purpose and status

NullByte is being rebuilt as a WPF application. The current repository contains a WPF presentation shell, the first small application-layer slice in `NullByte.Core`, and the initial runtime domain model in `NullByte.Domain`. The domain now owns a `GameState` aggregate, `Player`, `Networking.Network` and `Networking.Server` entities, and decimal money balances. M4 includes Core-owned game-time measurement, fixed-step accumulation, a scheduler loop and WPF game-session lifecycle integration. M5 introduced versioned local save serialization and storage, a Core save service, and manifest-driven loading/validation of authored network and progression content. M5.5 now binds sessions to a validated authored content identity, maps authored network definitions into runtime state through a Core-owned contract and Infrastructure adapter, and persists content identity in save files. Save format v2 includes `contentId` and `contentVersion`; v1 saves are migrated with an explicitly unknown identity and therefore cannot be restored into a content-bound session. The initial content format remains v1; no historical content schema exists yet.

This document describes the intended architecture and the rules to follow as those pieces are introduced. It distinguishes target boundaries from components that exist today. The milestone sequence is in `IMPLEMENTATION_PLAN.md`; `ROADMAP.md` records current progress.

## Target project responsibilities

| Project | Responsibility |
|---|---|
| `NullByte` | WPF executable, presentation, views, view models, navigation and composition root |
| `NullByte.Core` | Use cases, application lifecycle, orchestration and application-facing state |
| `NullByte.Domain` | Game state, entities, rules, domain services and simulation |
| `NullByte.Content` | Authored game-content definitions, schema/version information and content validation |
| `NullByte.ScriptApi` | Narrow, stable contracts and DTOs exposed to player scripts |
| `NullByte.Infrastructure` | Filesystem access, content loading, persistence and external integrations |

The current solution contains `NullByte`, `NullByte.Core`, `NullByte.Domain`, `NullByte.Content`, `NullByte.ScriptApi`, `NullByte.Infrastructure`, `Architecture.Tests`, `NullByte.Content.Tests`, `NullByte.Domain.Tests`, `NullByte.Core.Tests`, `NullByte.Infrastructure.Tests` and `NullByte.Presentation.Tests`. Domain and ScriptApi are dependency-free. Content contains network definitions and an authored progression foundation. Infrastructure maps the authored network into Core-owned runtime definitions; progression mapping remains future work.

## Dependency direction

The intended dependency direction is:

```text
        NullByte (WPF composition root)
             │                 │
             ▼                 ▼
        NullByte.Core ◄── NullByte.Infrastructure
             │                 │
             ▼                 ▼
        NullByte.Domain    NullByte.Content

        Future scripting runtime ─────> ScriptApi
```

This is a responsibility map, not a complete project-reference diagram. Actual references should be kept explicit and tested as projects are added.

- WPF calls application use cases; it does not own game rules.
- Core coordinates use cases and defines ports for external capabilities.
- Domain owns live game state and rules. It must not depend on WPF, Infrastructure, persistence technology or the scripting runtime.
- Content represents authored definitions, not live runtime objects. It must not depend on Domain, Core, WPF or Infrastructure.
- Infrastructure implements application-facing ports and handles external mechanisms such as files, serialization and storage.
- The future scripting runtime references ScriptApi rather than Domain or WPF.

The current compile-time dependency rules are enforced in `Architecture.Tests`. Infrastructure now contains the versioned save serializer and atomic local file store, and implements the Core-owned save-store contract:

| Layer | Forbidden dependencies | Allowed direction represented by the rules |
|---|---|---|
| Presentation (`NullByte`) | Domain, Content, ScriptApi | May depend on Core and Infrastructure |
| Core | Presentation, Content, Infrastructure | May depend on Domain |
| Domain | Presentation, Core, Content, ScriptApi, Infrastructure | No dependencies on the other current application layers |
| Content | Presentation, Core, Domain, ScriptApi | Independent authored-content model |
| ScriptApi | Presentation, Core, Domain, Content, Infrastructure | Independent public script contract |
| Infrastructure | Presentation, Domain, ScriptApi | May implement Core ports and use Content definitions; composed by WPF |

These are intentionally negative rules: they prevent dependencies in the wrong direction without requiring projects to reference every layer they are permitted to use. Infrastructure is now an established project boundary. It may implement Core ports and use Content definitions, but it must not depend on Presentation, Domain or ScriptApi. Core and Domain must not depend on Infrastructure.

The WPF layer should not mutate domain entities directly. It should invoke application operations and display view-model projections.

## WPF presentation

The WPF project is the executable host and presentation layer. Views define presentation; view models expose presentation state and commands. Keep game rules and persistence out of views and view models.

The existing shell uses CommunityToolkit.Mvvm. Continue using MVVM where it makes state and interactions testable, while avoiding unnecessary abstractions for simple presentation behavior. View models should project application state into bindable presentation state; they should not own session behavior or game rules.

Application startup and dependency composition belong at the host boundary. As the application layer is introduced, keep composition explicit and avoid allowing view models to construct infrastructure or domain services directly.

The concrete WPF folder, namespace, view-template and resource-dictionary conventions are documented in [`WPF_CONVENTIONS.md`](WPF_CONVENTIONS.md). Keep this architecture document focused on layer responsibilities and dependency direction; use that guide for presentation organization.

## Domain and state ownership

`NullByte.Domain` owns live game concepts, invariants and gameplay rules. It remains independently testable and free of UI concerns.

`GameState` is the aggregate root for one game session. It owns a `Player` and a `Network`; the player owns the player's money balance, while the `Networking.Network` entity owns its servers and their undirected connections. A server has an immutable `ServerId` distinct from its mutable hostname. `Networking.Network` is the authority for hostname lookup, uniqueness and renaming, so callers do not maintain parallel hostname/ID indexes. Connections are symmetric and cannot be self-links or duplicates.

Money balances are non-negative `decimal` properties on `Player` and `Server`. `Player` exposes `AddMoney` and `TrySubtractMoney` operations; no money value object or separate economy subsystem is introduced. Runtime server state currently includes hostname, money limits, security, RAM and root access. This is a foundation, not a complete simulation model.

Time-dependent operations should receive time as an explicit input, as `GameState` does for its creation timestamp. Avoid a wall-clock dependency in Domain. No random gameplay behavior exists in this milestone, so a random-source abstraction is deferred until a concrete operation needs it; deterministic tests should supply explicit inputs or a controlled source at that point.

`Domain.Simulation.IGameSimulation` defines the synchronous simulation boundary, and `GameSimulation` is its initial coordinator. Core supplies the current `GameState` and one positive fixed-step duration for each invocation. The coordinator currently validates its inputs but contains no gameplay systems; mechanics will be added in focused increments. Domain does not know about the game clock, scheduler, threads or application lifecycle.

**Mutable game state has one owner: a dedicated Core game thread.** The game thread owns the live Domain state, fixed-step simulation, game-time scheduler and queued script continuations. WPF and other background threads interact through asynchronous Core invocation APIs; they receive presentation-safe snapshots rather than references to mutable Domain objects. Domain remains unaware of threads and receives explicit time-step inputs. Do not introduce locks as a substitute for explicit ownership.

Core installs a custom `GameSynchronizationContext` on the dedicated thread. The `GameLoop` and `IGameThread` invocation contract are internal to `NullByte.Core`; they are implementation details, not application APIs exposed to WPF or other callers. Asynchronous operations started through the internal invocation contract capture this context, so their continuations return to the game thread after `await` (including `Task.Yield`). The context accepts posts from any thread, but only its owner drains a bounded batch each tick. Blocking cross-thread `Send` is unsupported. APIs that access live game state must verify game-thread access or marshal through this internal boundary. Code using `ConfigureAwait(false)` can leave the game thread and must not then access live state.

This model supports asynchronous scripts that yield while waiting for game-time delays or other asynchronous operations. `async` does not make CPU-bound script code parallel: a script that does not yield blocks the game thread. Script execution will therefore need cancellation and execution/instruction budgets before untrusted or runaway scripts are supported.

### Game time and fixed-step simulation

Game time is measured in `NullByte.Core` using a monotonic `TimeProvider`; Domain must never read the system clock. `GameClock` has stopped, running and paused states. Starting begins a new elapsed-time interval, pausing freezes elapsed game time, resuming establishes a new monotonic baseline, and stopping retains the accumulated elapsed time. Its `SpeedMultiplier` defaults to `1.0` and scales game-time advancement relative to real time. Zero freezes game-time advancement while the clock remains running; negative and non-finite values are rejected. Changing speed commits elapsed time at the previous rate before applying the new rate, so no time is lost or retroactively rescaled. The multiplier is retained across start/reset operations. Time spent explicitly paused or while the application is closed is not added to game time; offline progression is not currently supported.

Simulation uses a fixed timestep. `FixedTimestepAccumulator` converts elapsed game time into a count of complete fixed steps and retains the fractional remainder for the next update. `FixedStepSimulation` executes bounded catch-up work and invokes the synchronous simulation callback with an explicit fixed duration for each step. The dedicated `Simulation.GameLoop` owns the OS thread, installs and pumps the synchronization context, runs fixed-step simulation sequentially and updates the scheduler against successfully processed simulation time.

The game thread ticks approximately every 16 ms (or sooner when queued work signals it), executes at most five 50 ms simulation steps per update, and retains any remaining complete steps for later updates. The `GameScheduler` advances only after a fixed simulation step succeeds; delays are measured against processed simulation time, not raw `GameClock.Elapsed`. It is updated after fixed-step processing, so an accumulated backlog cannot make a delay complete ahead of the simulated world. Session reset clears the scheduler and fixed-step accumulator baseline; save restoration aligns both to the restored elapsed time and cancels pending delays, which are not persisted. Structured logging reports sustained backlog, slow updates, recovery and failures. Normal updates do not produce routine informational log entries. The WPF composition root currently configures the Debug logging provider; persistent file logging and lifecycle logging remain future work. The threading and timing foundation and initial WPF game-session hosting are implemented. The session lifecycle creates and resets Domain state on the game thread, exposes immutable snapshots, and supports pause, resume and speed control. Actual Domain simulation remains outstanding.

## Core application layer

The Core project coordinates player-facing use cases and the lifecycle of a game session. It translates between presentation requests and domain operations, and exposes application-facing state suitable for presentation.

The initial `NullByte.Core.Terminal` slice demonstrates this boundary:

- `TerminalSession` owns the terminal prompt and transcript, accepts submitted commands and coordinates dispatch.
- `ITerminalSession` exposes the session contract, transcript notifications and command-submission operation.
- `ITerminalCommandDispatcher` separates command dispatch from session state; the initial dispatcher supports `help`, `clear` and unknown-command feedback.
- The WPF view model projects output entries into presentation-specific line models and forwards input submission. It does not own command behavior or transcript state.

The `NullByte.Core.GameSessions.GameSession` service owns the active `GameState`, `GameClock`, dedicated `GameLoop` and the identity of the selected authored content set. It loads a `GameRuntimeContent` value through the Core-owned `IGameRuntimeContentProvider` contract before creating a session. Infrastructure implements that provider by adapting the validated `NullByte.Content` network definitions; Core does not reference Content or Infrastructure. `InitialGameStateFactory` builds Domain servers and undirected connections from those runtime definitions, assigning new stable runtime server IDs. The initial player balance remains 1,000 because player-start configuration is not yet part of the authored content schema. Reset reuses the session's loaded content. Save snapshots carry `contentId` and `contentVersion`; restoration checks both for an exact match before building a replacement state or changing the clock. Save format v2 persists those fields. The v1-to-v2 migration marks legacy identity as `legacy.unknown` / `unknown`, so Core rejects those saves as incompatible rather than guessing their content source. `GameSaveService` coordinates save/load use cases through the Core-owned `IGameSaveStore` contract. Infrastructure implements that contract with `GameSaveFileStore`, while the WPF composition root registers the serializer, store, content loader and runtime-content adapter. Startup still begins a new game automatically; explicit load behavior remains available through developer diagnostics in Debug builds.

Player-facing gameplay interactions belong in focused Core application use cases. Each use case should express a specific player intention, execute any access to live Domain state on the game thread through `IGameThread`, and return an immutable result or read model. Mutable Domain entities must not cross into Presentation. Keep the API narrow and intention-specific: do not introduce a generic command bus, event bus or handler framework without a demonstrated need. Core coordinates the operation; Domain owns its rules and invariants.

Concrete gameplay use cases should be introduced alongside the Domain behavior they require, rather than creating placeholder operations or an empty action-service abstraction. The existing terminal dispatcher is a separate, presentation-neutral command-input mechanism and is not the game-action API. Keep filesystem, serialization and external APIs in Infrastructure.

## Content model and loading

`NullByte.Content` is the model for authored game definitions, including network/server configuration, progression, narrative discoveries, narrative events and dialogue. The network slice defines servers and undirected server connections, with validation for server values, unique hostnames and ports, valid endpoints, self-links and duplicate undirected links. The initial progression slice defines capabilities, systems, fact-triggered milestones and programs. Its shared condition tree supports AllOf, AnyOf and Not composition with capability-available and milestone-completed leaves. The content validator checks structural rules, references and context-specific condition rules. Programs describe their price, optional purchase conditions and granted capabilities; ownership remains runtime state. Narrative definitions, content schema/versioning and loading remain planned.

Content definitions are not live game entities and must not double as save-game models. Infrastructure locates and reads files, deserializes and validates them into Content types, then adapts the authored network into the Core-owned `GameRuntimeContent` representation through `GameRuntimeContentProvider`. Core maps that representation into Domain entities without taking a dependency on Content. The adapter carries `contentId` and `contentVersion` with the runtime network. Progression definitions are loaded and validated but are not yet mapped into runtime state.

A future content editor should reference Content and its validation facilities, not Domain or the running game host.


### Authored progression and narrative

The target content model treats progression and narrative as authored data rather than coordinator-specific code.

- NullByte.Content owns strongly typed definitions for gameplay milestones, capabilities, systems, programs, narrative messages, discoveries and graph-based dialogue.
- A shared, typed condition model is authored in Content. The current condition tree supports AllOf, AnyOf and Not composition, with capability-available and milestone-completed leaves. Each use site declares which condition kinds are legal; the language is deliberately limited and is not a general scripting or quest language.
- Content definitions and runtime state remain separate. Because Core and Domain must not reference Content, Infrastructure maps validated Content definitions into runtime representations owned by the application boundary. Core evaluates those runtime conditions against runtime state; Domain remains unaware of authored content.
- Content is organized by concept for progression definitions and by act for narrative material. IDs are stable and globally unique within a content set; file order has no gameplay meaning.
- Structural and cross-reference validation belongs to Content. Infrastructure owns file discovery, deserialization, schema compatibility and loading diagnostics. Integration tests validate references to the code-owned fact vocabulary and command/capability registry.

### Gameplay facts and progression

Gameplay code reports meaningful occurrences; authored content determines their progression and narrative meaning.

A **fact** represents an occurrence, not persistent state. For example, a successful activity start may produce an activity.started fact with only the payload fields needed by content, such as activity kind and course identifier. Facts are typed at the gameplay/application boundary and have a centrally declared vocabulary and payload schema. Avoid an unrestricted string/dictionary event bus.

Facts are not persisted as an event history. The runtime persists their durable consequences where required: completed milestone IDs, owned program IDs, read discovery IDs, completed dialogue IDs and choices, and message-delivery state. A fact's small payload is passed through the processing pipeline for conditions and message placeholders.

Milestones are triggered by matching facts, optionally filtered by payload. Gameplay services do not know milestone IDs, narrative message IDs or story text. Failed actions must not publish success facts. Condition-triggered milestones are deferred; aggregate conditions can be used directly for capability or narrative availability without creating milestone dependency cycles.

### Capabilities and programs

Capabilities represent actions or features the player may use. Effective capabilities are derived from their authored unlock conditions and runtime state rather than maintained as a second manually synchronized grant list.

Programs are owned tools. Ownership is persisted separately from capability availability. For the initial model, program effects are represented through capability grants: an owned/usable program contributes its authored capabilities, and gameplay mechanics and commands check capabilities rather than program ownership directly. This preserves the distinction between owning a tool and what the player can currently do, while leaving room for later installation or activation rules.

Systems group related capabilities. A capability map is a derived read model for tooling, help and editor views; it is not a second source of truth. Command requirements are declared by the command registry, not duplicated in narrative content. Content may refer to command metadata when rendering contextual guidance, but command lists are derived.

### Narrative processing and delivery

Core coordinates fact processing through focused components rather than a single all-purpose narrative coordinator. The processing flow records newly satisfied fact-triggered milestones, recomputes effective capabilities, evaluates newly eligible narrative messages and dialogue scenes, and emits presentation-neutral delivery items. Condition evaluation is side-effect-free.

Narrative messages are queued while the command that caused them is executing. The application host drains the queue only after the command has completed, preserving the command output before its narrative messages. Delivery is acknowledged when the host accepts/presents the queued item, not merely when content becomes eligible. Pending delivery state must survive the relevant lifecycle boundary so a message is not silently lost if presentation is delayed. Exact queue ownership and failure/retry behavior belong to the application lifecycle design.

Discoveries are independent authored narrative definitions that may be associated with a virtual file. A discovery is recorded only through the relevant successful player interaction; editor previews and internal file reads do not count. Dialogue remains graph-based, with topics initiated by the player and scenes initiated by the narrative system. Dialogue choices are committed only when a conversation completes; interrupted conversations do not persist incomplete choices.

### Content compatibility and migration

Authored content has an explicit format version. Loading validates the version before constructing runtime definitions. When a content format changes, use explicit, ordered migrations from supported older versions to the current schema, following the versioned save-game migration strategy used by the legacy implementation. Do not silently reinterpret old content or rely on ad-hoc fallback defaults. Migration functions should be deterministic and covered by tests for each supported source version.

Content format compatibility and save-game compatibility are distinct: each has its own format version and migration pipeline. In addition, a loaded content set has an identity that saved games must be compatible with.

The content manifest carries three separate values:
- `formatVersion` identifies the structure of the manifest and referenced content documents. It is validated by the content loader and is independent of save files.
- `contentId` is a stable identifier for the content set (for example, `nullbyte.default`); it should not change merely because the content is revised.
- `contentVersion` identifies a particular authored revision of that content set. It is manually maintained and is not the same as the content file-format version.

When authored content is associated with a running game session, save metadata records `contentId` and `contentVersion`, but not the content `formatVersion`. Before restoring a save, the application compares the saved identity with the content set selected for the session. The initial policy is strict: both ID and version must match exactly; a different ID or version is a compatibility error, and the active session must remain unchanged. Save format v2 carries this metadata. The explicit v1-to-v2 save migration preserves the absence of identity by assigning a reserved unknown sentinel; such a save can be parsed but cannot pass session compatibility validation. Unsupported content format versions are rejected separately by the content loader. The current loader distinguishes a missing format version, an unsupported older version (for which no migration exists yet) and a newer version. It validates non-empty, whitespace-normalized content identity metadata and rejects rooted, traversal, out-of-root and symbolic-link/reparse-point document references before reading files. It aggregates independent document diagnostics but only returns a complete validated content set. Actual content migration steps are deferred until a historical format exists.

This session/save integration is a future requirement; the current M5 content loader does not yet associate content with a game session. If a later design needs saves to work across content revisions, introduce explicit compatibility rules or migrations rather than weakening the comparison implicitly. Stable authored IDs should be retained where possible; intentional ID changes require explicit mappings for persisted references.

### Deferred design decisions

The following are intentionally not settled by this architecture:

- Freeplay semantics beyond the general requirement that game-mode policy remains outside the condition evaluator.
- Whether prestige resets, preserves or transforms narrative/progression state. Investigate this when prestige is designed.
- The detailed fact-processing pipeline and its ordering/retry semantics. State-changing fact processing must execute on the game thread, but its application-level orchestration is deferred until the relevant gameplay operations exist.
- The exact presentation acknowledgement/retry policy for queued messages.

## Persistence

Persistence mechanisms belong in Infrastructure, behind application-facing contracts defined in Core. `GameSaveSnapshot` is the immutable application-level representation; `IGameSaveStore` is the Core-owned storage port; `GameSaveService` coordinates capture, storage and restoration. Infrastructure owns the current on-disk DTOs, versioned JSON serializer and atomic `GameSaveFileStore`. Loading reconstructs runtime state through `IGameSession`; it does not deserialize arbitrary live services, view models, threads or running processes. The current save format is v2 and persists the selected contentId/contentVersion alongside the game state. The migration dispatcher upgrades v1 payloads by assigning a reserved unknown identity because those saves predate content binding; they can be parsed but fail the session's exact content-compatibility check. Future save migrations remain explicit and ordered.

Keep authored-content loading separate from save-game persistence. They have different schemas, versioning and lifecycle concerns. The application coordinates compatibility when a session is tied to a content set: Infrastructure persists the content identity as data, while Core/application orchestration compares it before restoring state. Core must use its own application-level identity value/contract and must not reference `NullByte.Content`; Infrastructure remains responsible for manifest parsing and serialization, not the compatibility policy.

## Script API and runtime

`NullByte.ScriptApi` is a narrow public contract for player scripts. It may contain script-facing interfaces, DTOs, value types, enums, result types and required metadata. It must not expose internal Domain entities, application services, WPF types, Infrastructure types or arbitrary host objects.

The assembly currently contains only the empty `IScriptApi` marker interface. This establishes the public contract boundary without guessing at script operations before the scripting runtime and its first use cases are designed. The future application adapter will implement the contract and translate calls into application/domain operations. The scripting runtime should compile against ScriptApi and explicitly approved framework references, not Domain.

**Security qualification:** a separate assembly creates a useful compile-time/API boundary; it is not a security sandbox. Runtime restrictions, host-object exposure, resource limits and failure containment require separate design and tests. In-process .NET code must not be treated as safe for determined attackers merely because its API assembly is small.

## External integrations

The VS Code extension is retained as a separate tool and is not part of the initial .NET solution. Reconnect it only after the new application and protocol boundaries exist.

Future editor/game communication should cross an explicit application-facing protocol boundary. External tools must not receive direct access to mutable domain objects.

## Testing

Tests are split by responsibility: `NullByte.Core.Tests` covers application-layer behavior and time primitives without WPF, `NullByte.Presentation.Tests` covers WPF presentation and its integration with Core, `Architecture.Tests` enforces project boundaries, `NullByte.Content.Tests` covers pure content validation, and `NullByte.Domain.Tests` covers domain invariants and state transitions. `Architecture.Tests` uses the [ArchUnitNET](https://github.com/TNG/ArchUnitNET) framework to express and verify compile-time dependency rules between assemblies. Keep content tests independent of WPF and runtime projects.

Every test project has an `Infrastructure/` folder for project-local reusable setup such as harnesses, fixtures, builders, factories and fakes. Keep one-off setup in the test class; infrastructure should contain support code, not assertions or test cases. Test method names follow `MethodName_StateUnderTest_ExpectedBehavior`; see `DEVELOPMENT.md` for the detailed convention.

Prefer deterministic tests, explicit seams and small integration tests at boundaries. Test project-reference rules so architectural constraints remain enforceable.

## Architectural warning signs

Stop and reconsider when:

- gameplay rules appear in WPF views or view models;
- WPF directly mutates Domain entities;
- Domain references WPF, Infrastructure or persistence technology;
- Content definitions are reused as live runtime or save-game objects;
- Infrastructure leaks into presentation or Domain;
- scripts receive internal application/domain objects;
- mutable state has unclear ownership;
- tests depend on real-time delays or uncontrolled randomness;
- a project or abstraction exists without a meaningful responsibility.

## Core principles

1. **Presentation is not gameplay.** WPF displays state and invokes use cases.
2. **Domain owns rules.** Keep gameplay independent of WPF.
3. **Core coordinates.** Use cases form the boundary between presentation and domain.
4. **Content is not runtime state.** Authored definitions remain independently reusable.
5. **Infrastructure handles mechanisms.** Files, serialization and external integrations stay outside Domain.
6. **Persistence is explicit and versioned.**
7. **Script surface is narrow.** Assembly separation is not sandboxing.
8. **Build vertical slices.** Add only the boundaries needed for the next coherent capability.
