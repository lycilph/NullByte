# GameEngine Registered Handler Architecture

> **Historical:** Retained for design history only. This file is not an active specification; current behavior is documented in `Docs/`.

**Status:** Historical — implemented
**Related issue:** [#358 — Refactor GameEngine to use registered handlers](https://github.com/lycilph/NullByte/issues/358)
**Owning project:** `NullByte.Core`

## 1. Context and problem

`GameEngine` currently contains multiple responsibilities distributed across partial-class files. These include command dispatch, query handling, gameplay operations and simulation advancement.

Although partial classes divide the source into files, they do not establish independent ownership boundaries. The engine remains responsible for knowing about individual gameplay features and their implementations.

The objective is to move feature-specific execution into registered handlers while retaining `GameEngine` as the synchronous state executor invoked by the game loop.

This refactor must preserve the existing game-loop, threading, command, query, event and state-ownership contracts. It changes only the internal structure of `NullByte.Core.Runtime`; it does not move loop, mailbox, Rx publication or session-replacement responsibilities out of `GameRuntime`, `GameRuntime`'s loop thread or `GameSession`.

## 2. Goals

- Reduce the responsibilities and implementation size of `GameEngine`.
- Establish clear ownership of command, query and update behavior within gameplay features.
- Replace direct feature-specific dispatch with explicit typed handler registration.
- Make handler registration deterministic and validated during engine construction, while preserving clear runtime diagnostics for unregistered message types.
- Provide one shared context abstraction, implemented through compile-time read-only and mutating role interfaces, for all handler types.
- Separate simulation updates from command and query dispatch with one deterministic, explicitly ordered update pipeline.
- Preserve the existing public `IGame` contract, game-loop semantics and observable behavior.
- Allow gameplay features to be migrated incrementally behind an approved ownership mapping.

## 3. Non-goals

This refactor does not aim to:

- Introduce a general-purpose dependency injection framework.
- Introduce reflection-based handler discovery or reflection-based invocation.
- Introduce a generic message bus or mediator framework with middleware, pipelines or dynamic dispatch.
- Replace the existing command and query contracts.
- Change the game-state ownership or threading model.
- Move thread ownership, mailbox queueing, Rx delivery, task completion or session swapping into `GameEngine`.
- Change gameplay rules, balance, content or progression behavior.
- Introduce a separate project for gameplay features.
- Require one source file or class for every individual command or query.
- Redesign the event or Rx delivery architecture.
- Change the behavior of unknown/unregistered commands and queries from their current public outcomes.

## 4. Architectural decisions

The following decisions are agreed and form the target architecture.

| Concern | Decision |
|---|---|
| Runtime ownership | `GameRuntime` keeps the owner thread, FIFO mailbox, Rx streams, publication and task completion. `GameSession` keeps hot-swap replacement. |
| Engine role | `GameEngine` remains internal and synchronous under the loop; it owns mutable state mutation, fixed-step advance, event collection and view construction for a publication, and invokes registries/pipelines. |
| Registration | Each gameplay feature owns its registration method; the central registry owns typed dispatch entries and validates them during construction. |
| Handler context | All handler types receive role-appropriate views of one shared context implementation. Queries receive a strictly read-only context with no event-emission or mutation capability. |
| Simulation updates | A separate, explicitly ordered update pipeline executes registered update handlers with unique order values. |
| Dispatch mechanism | Registration and lookup are statically typed wrappers keyed by closed message type; no reflection discovery or reflection invocation is used. |

### 4.1 Runtime and GameEngine responsibilities

`GameRuntime` remains responsible for:

- Owning the dedicated game-owner thread.
- Processing the command and query FIFO mailbox.
- Managing batching, wake-up and fixed-step scheduling around `GameEngine.Advance`.
- Publishing `GamePublication` views and stamping/emitting events through Rx.
- Completing submitted command and query tasks after publication.

`GameSession` remains responsible for:

- Forwarding `IGame` calls to the active runtime.
- Switching view and event streams to a replacement runtime.
- Disposing the replaced runtime after the switch.

`GameEngine` remains an internal synchronous collaborator invoked only on the game-owner thread. It is responsible for:

- Owning mutable game state and feature capability implementations.
- Dispatching commands and queries through their registered typed handlers.
- Managing fixed-step timing accumulation within `Advance` and invoking the update pipeline for each due fixed step.
- Collecting events emitted by handlers and update handlers into the pending publication for the current loop batch.
- Stamping event sequence numbers, building immutable `GameView` publications and returning `GamePublication` to `GameRuntime`.
- Validating and constructing handler registrations deterministically.

`GameEngine` must not contain feature-specific command, query or simulation implementations, and must not own the loop thread, mailbox, Rx subjects, task completion or session lifecycle.

### 4.2 Command handlers

Command handlers execute state-changing operations for their respective features. Handlers are feature-owned classes/modules; they are not partial methods of `GameEngine`.

A command handler has the typed contract:

```csharp
internal interface ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    CommandResult<TResult> Handle(
        TCommand command,
        Actor actor,
        IGameCommandContext context);
}
```

A handler must:

- Handle one or more related command types through one or more typed registrations.
- Receive the initiating `Actor` explicitly.
- Receive only the command context role (`IGameCommandContext`), not a `GameEngine` or whole `GameState` reference.
- Validate expected rejection conditions before mutation.
- Modify game state only when invoked on the game-owner thread.
- Return the existing typed command result.
- Collect or emit events only through the context's event-collection facility.
- Execute synchronously.
- Perform no I/O and never block.
- Never call back into `IGame`, `GameRuntime` or `GameEngine`.
- Never publish views, complete tasks, commit publications or access scheduler/lifecycle controls.

Ordinary gameplay rejection must continue to use `CommandResult.Rejected`, not exceptions.

Handlers must not expose mutable state to callers.

### 4.3 Query handlers

Query handlers implement read-only access to game information through the typed contract:

```csharp
internal interface IQueryHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    TResult Handle(TQuery query, IGameQueryContext context);
}
```

A query handler must:

- Handle one or more related query types through typed registrations.
- Execute on the game-owner thread through the existing mailbox.
- Receive only `IGameQueryContext`, whose compile-time surface provides no mutation or event-emission capability.
- Return immutable query results.
- Never mutate game state or collect/emit events.
- Perform no I/O and never block.
- Never call back into `IGame`, `GameRuntime` or `GameEngine`.

The existing distinction between immutable views and on-demand queries remains unchanged.

### 4.4 Shared handler context

All command, query and update handlers are served by one internal context implementation owned by the engine, but each handler role receives only a narrowed compile-time interface. The context is not a service locator and exposes no generic service-resolution method.

```csharp
internal interface IGameReadContext
{
    GameSetup Setup { get; }
    GameClock Clock { get; }
}

internal interface IGameQueryContext : IGameReadContext
{
}

internal interface IGameCommandContext : IGameReadContext
{
    void Emit(GameEvent gameEvent);
}

internal interface IGameUpdateContext : IGameReadContext
{
    TimeSpan FixedStep { get; }
    void Emit(GameEvent gameEvent);
}
```

The exact feature capability members exposed to handlers are defined as follows:

- Feature-specific operations are exposed through explicit, feature-owned capability interfaces composed into the role passed to handlers, or through the feature's registered handler implementation receiving its owning state module.
- No context interface exposes `GameState`, `GameEngine`, `GameRuntime`, the mailbox, Rx subjects, publication/commit methods, snapshot restore, clock mutation (`Speed`/`IsPaused`), or lifecycle controls.
- A feature handler receives only the capabilities required by the approved Phase 1 mapping. Cross-feature effects (for example awarding skill experience, changing player money, or network state operations) must be explicit named capability operations, not broad mutable state access.
- The concrete mutating context implementation is not passed to query handlers. Query handlers receive a dedicated read-only context facade that has no path to mutable engine state at compile time.
- Event capability is **collection only** (`Emit` adds a pending event through the engine's existing event boundary). Publication, Rx `OnNext`, sequence stamping and task completion stay in the engine/runtime boundary.

Constraints:

- Handlers receive context/capabilities rather than a `GameEngine` reference and do not retain context references across invocations.
- The context must not expose engine lifecycle, mailbox or scheduling controls.
- Query execution must remain read-only structurally, not merely by convention.
- State mutation must remain restricted to command and update execution on the owner thread.
- The context must not introduce independent state or threading ownership.
- Adding capabilities requires modifying the approved Phase 1 capability list; it is not an implementation-time free choice.

The exact capability interface members and owning feature for each member must be included in the Phase 1 mapping table and approved before Phase 2 begins.

### 4.5 Feature-owned registration

Each gameplay feature provides an explicit registration method. Registration is responsible for registering that feature's:

- Command handlers.
- Query handlers.
- Update handlers, when the feature needs simulation advancement.

The engine composition root inside `NullByte.Core.Runtime` invokes each feature's registration method when constructing the handler registry. The engine composition root is Core code (a deterministic list of feature registration calls in `GameEngine` construction or a Core factory it invokes); `NullByte.Presentation` does not construct or extend Core's handler registry.

The central registry owns the resulting registrations and provides typed dispatch lookup. It does not own feature-specific registration definitions.

Registration must be explicit and statically discoverable. Reflection scanning and assembly-wide automatic discovery are not permitted.

#### Registration contracts

Registration uses typed generic methods that wrap handlers in closed-type registration objects; dispatch performs a single typed cast at the dispatch boundary without reflection:

```csharp
internal sealed class GameHandlerRegistry
{
    public void RegisterCommand<TCommand, TResult>(
        ICommandHandler<TCommand, TResult> handler)
        where TCommand : ICommand<TResult>;

    public void RegisterQuery<TQuery, TResult>(
        IQueryHandler<TQuery, TResult> handler)
        where TQuery : IQuery<TResult>;

    public void RegisterUpdate(
        IGameUpdateHandler handler,
        int order);
}
```

- Command and query lookups are keyed by the closed message `Type`; each registered wrapper holds the strongly typed handler and casts the request/result only inside the wrapper boundary.
- An update registration has a non-negative finite integer `order`. Each order value must be unique across update registrations; equal order values are rejected rather than tie-broken. Smaller order values execute first; registration order does not otherwise determine execution order.
- `IGameUpdateHandler` has the typed contract `void Handle(IGameUpdateContext context)`.

The registry must validate registrations during construction. At minimum:

- Duplicate command registrations (same closed command type) are rejected with an exception naming the message type and both contenders where available.
- Duplicate query registrations are rejected with the same diagnostic quality.
- Negative, duplicate, missing or otherwise invalid update order registrations are rejected.
- Missing handlers for dispatched message types produce a clear diagnostic at dispatch rather than an unexplained runtime failure. Because reflection-based type enumeration is forbidden, missing/unregistered message types are detected when dispatched, not during construction.

A feature does not need to register an update handler if it has no ongoing simulation work.

#### Decision rationale and trade-off

The existing architecture (`Docs/ARCHITECTURE.md` and `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md`) calls for a feature-grouped switch/handler without registries. Moving handler code into feature modules alone would shrink `GameEngine` without registering dispatch entries. This spec intentionally replaces that earlier dispatch statement because issue #358 requires explicit feature-owned registration so that:

- feature dispatch ownership is visible at each feature's registration point;
- the engine no longer references feature handler methods in a central switch;
- migrations can be performed feature-by-feature without editing the central engine dispatch switch.

The trade-off is that dispatch completeness is no longer a closed switch edit; it becomes a registration test obligation plus runtime diagnostics and constructor validation. This spec accepts that cost to gain feature-owned registration. This decision and its trade-off are recorded here and must be reflected in the accepted architecture proposal and living architecture behavior when implemented, as described in §10.

### 4.6 Update pipeline

Simulation advancement is handled through a dedicated update pipeline, separate from command and query dispatch.

Features register their update handlers through their feature registration methods with unique `order` values.

The pipeline:

- Maintains a deterministic ascending execution order defined by `order`.
- Rejects duplicate or invalid order values during construction.
- Executes handlers synchronously.
- Supplies the shared read context through `IGameUpdateContext` and the elapsed fixed-step duration via `FixedStep`.
- Executes only on the game-owner thread.
- Is invoked by the engine once per due fixed step as part of normal fixed-step advancement.

Update handlers must not independently schedule work, create background tasks or access mutable state outside the game loop.

For the initial migration, the existing three simulation stages remain the update pipeline stages in their current exact order:

| Order | Feature owner | Responsibility |
|---|---|---|
| 100 | Operations | Advance active timed operations in start order and resolve completions in the same order, preserving per-operation resolution order, random draws, events and state mutations. Operation kind-specific completion logic belongs to feature modules and is called from this handler; it is not split into separate update handlers that could reorder interleaved operation completions. |
| 200 | Activities | Advance the active activity kind (study, faction work, company work, crime) with the existing per-kind validation, money/skill/standing/random behavior and event order. Cross-feature work uses explicit approved capability operations. |
| 300 | Botnet | Advance passive botnet production and record earnings silently. |

Any finer-grained split, additional update handler, or reordering requires an approved update to the Phase 1 mapping before implementation. The observable fixed-step order of operations → activity → botnet and all within-stage order must be preserved unless that mapping explicitly changes it as a separate approved behavior change (not part of this refactor).

Not every gameplay feature requires an update handler.

### 4.7 Engine composition

`GameEngine` constructs its `GameHandlerRegistry` and `GameUpdatePipeline` once during engine construction, then invokes the ordered list of Core feature registration methods. Registration happens before the engine becomes reachable by the loop. Restore construction uses the same registration path as fresh-run construction. Registry and pipeline state are immutable after construction.

## 5. Execution flows

### 5.1 Command execution

1. A caller submits a typed command through `IGame.SendAsync` (through `GameSession`/`GameRuntime`).
2. `GameRuntime` enqueues the command in the existing FIFO mailbox.
3. The `GameRuntime` loop receives the command on its owner thread and invokes `GameEngine.ExecuteCommand` on the loop thread.
4. The command dispatcher resolves the registered typed handler; if none is registered, it returns `CommandResult<TResult>.Failed("No handler is registered for command '<Type>'.")` without mutation, preserving the current unknown-command behavior.
5. The handler executes with the `Actor` and `IGameCommandContext`.
6. The handler validates and applies its state changes, collecting events through the context event sink.
7. `GameEngine` completes event sequence stamping and constructs the immutable publication.
8. `GameRuntime` publishes the view/events and completes the submitted task with its command result.

The public submission contract and completion semantics must not change.

### 5.2 Query execution

1. A caller submits a typed query through `IGame.QueryAsync`.
2. `GameRuntime` enqueues the query in the existing FIFO mailbox.
3. The `GameRuntime` loop receives the query on its owner thread and invokes `GameEngine.ExecuteQuery` on the loop thread.
4. The query dispatcher resolves the registered typed handler; if none is registered, it throws `NotSupportedException("No handler is registered for query '<Type>'.")`, preserving the current unknown-query behavior.
5. The handler executes with the read-only `IGameQueryContext`.
6. The handler returns an immutable result without mutating state or collecting events.
7. `GameRuntime` completes the query task using the existing batch semantics.

Queries must not modify state or emit state-changing events.

### 5.3 Simulation update

1. `GameRuntime` supplies elapsed real time to `GameEngine.Advance` on the owner thread.
2. `GameEngine` determines due fixed steps using existing timing, speed, pause, catch-up and accumulation semantics.
3. For each due fixed step, the engine invokes the update pipeline with `FixedStep`.
4. The pipeline executes registered update handlers in ascending `order` (`100 Operations`, `200 Activities`, `300 Botnet` initially), each with `IGameUpdateContext`.
5. Each handler advances its feature's simulation state and collects events through `Emit`.
6. `GameEngine` completes the publication; `GameRuntime` performs normal publication and event delivery.

The refactor must preserve the current fixed-step duration, catch-up limits, timing semantics, random-state consumption, and observable ordering of state effects and events.

## 6. Feature ownership and organization

Handlers belong to the gameplay feature whose behavior they implement. Actual existing Core feature modules are:

- `Network` (servers, connections, ports, root/backdoor state)
- `Files`
- `Operations` (timed operations and operation completion advancement)
- `Activities` (study, faction work, company work, crime activity state and advancement)
- `Companies`
- `Factions`
- `Augmentations`
- `Hardware`
- `Programs`
- `Botnet`
- `Chronicle` (narrative entries, dialogue, discoveries, unlocks)
- `EventRules`
- `Player` and `Skills`
- `Economy`

These are the actual module names in `NullByte.Core/Gameplay/`. The implementation may group related command/query handlers inside a feature per the conventions in `Docs/ARCHITECTURE.md`, but must not invent feature boundaries unrelated to these modules or force existing state ownership across artificial groups. Cross-feature dependencies must be represented by explicit capability operations in the approved Phase 1 mapping rather than direct mutation of another feature's state.

The conceptual organization is:

```text
NullByte.Core/
├── Runtime/
│   ├── GameRuntime                 (unchanged: thread, mailbox, Rx, task completion)
│   ├── GameSession                 (unchanged: hot-swap)
│   ├── GameEngine
│   ├── GameHandlerRegistry
│   ├── GameCommandDispatcher
│   ├── GameUpdatePipeline
│   └── Handlers/
│       ├── IGameReadContext
│       ├── IGameQueryContext
│       ├── IGameCommandContext
│       ├── IGameUpdateContext
│       ├── ICommandHandler
│       ├── IQueryHandler
│       └── IGameUpdateHandler
└── Gameplay/
    ├── Network/
    │   ├── NetworkMessages.cs
    │   ├── NetworkState / formulas / snapshots
    │   ├── NetworkHandlers.cs
    │   └── NetworkFeatureRegistration.cs
    ├── Files/
    ├── Operations/
    ├── Activities/
    ├── Companies/
    ├── Factions/
    ├── Augmentations/
    ├── Hardware/
    ├── Programs/
    ├── Botnet/
    ├── Chronicle/
    ├── EventRules/
    ├── Player/
    └── Skills/
```

This structure is illustrative of naming and ownership. Actual paths must follow existing naming conventions (`Gameplay/<Feature>/*Messages.cs` remains the message home, one concern per file name) and avoid unnecessary file or folder movement. Engine/registry/pipeline/context infrastructure belongs under `Runtime/`, not a second `Gameplay/GameEngine/` tree.

## 7. Migration strategy

The refactor must be incremental and behavior-preserving.

### Phase 1 — Inventory and mapping (blocking approval gate)

- Inspect all `GameEngine.*.cs` partial files and existing feature modules.
- Inventory public and internal methods and every command, query, simulation stage and helper.
- Identify command dispatch, query dispatch, state mutation, simulation advancement, event handling and orchestration responsibilities.
- Map each method/message/update stage to its proposed owner, including:
  - command/query type, result type and owning feature registration method;
  - required context capability interfaces and capability members;
  - cross-feature dependencies and explicit capability operations;
  - event order, random draws, rejection codes and state-transition constraints;
  - update handler ownership and order (including the initial `100/200/300` stages and any proposed finer split);
  - methods that remain in `GameEngine`.
- Add a baseline regression test set for event ordering, rejection behavior, fixed-step order, random consumption and snapshot/view output before substantial code movement.
- Record behavior/policy for unknown message types and constructor validation.

**Deliverable:** An agreed and recorded method-to-handler/pipeline/context mapping, including the capability list and update order table, approved before Phase 2 or any feature code movement. Phase 1 approval is a hard gate.

### Phase 2 — Handler infrastructure

Introduce:

- Shared handler context contracts and read-only/query facade plus mutating command/update role interfaces.
- Typed command, query and update handler contracts.
- Central typed handler registry with construction validation and runtime missing-handler diagnostics.
- Command and query dispatchers.
- Dedicated update pipeline with unique ordered registrations.
- Core feature registration composition root and registration validation tests.

The existing game behavior must remain unchanged in this phase. Until a message type is migrated, its existing switch/handler path remains the single path for that type. A message type may not be served by both the legacy switch and the registry at the same time. No feature registration is wired to a migrated type until its migration phase pins equivalent behavior with tests.

### Phase 3 — First feature migration

Migrate the first feature slice named in the approved Phase 1 mapping (the existing server/network command and query slice is the initial candidate).

- Create feature-owned handler and registration code for that slice.
- Register handlers through the owning feature registration method.
- Route that slice through the registry, removing its legacy switch cases/handler path as part of the same slice; do not leave both paths active for the same message type.
- Keep public engine-facing contracts unchanged.
- Add focused tests for registration, dispatch, unknown-type behavior and behavior equivalence.

This phase validates the architecture before wider migration.

### Phase 4 — Remaining feature migrations

Migrate the remaining features in coherent groups in the order approved during Phase 1. Use the actual feature modules listed in §6; do not use unrelated feature names. For each slice, remove the migrated legacy path when the registry path is enabled.

### Phase 5 — Simulation migration

- Move the initial update stages into the approved feature-owned update handlers at orders `100` (Operations), `200` (Activities) and `300` (Botnet).
- Keep feature-specific advancement code in feature modules.
- Register update handlers through their owning feature registration methods.
- Preserve the exact within-stage ordering, event ordering, random consumption and fixed-step semantics.
- Verify timing and event semantics with the Phase 1 regression tests.

Any finer-grained split or reordering requires an approved Phase 1 mapping update before implementation.

### Phase 6 — Cleanup

- Remove obsolete feature-specific engine partials.
- Remove old dispatch paths and any temporary forwarding methods once their slice is migrated and tested.
- Remove duplicate or obsolete orchestration code.
- Confirm that no feature-specific implementation remains in `GameEngine`.
- Update architecture documentation per §10.

## 8. Compatibility and invariants

The following existing contracts must remain intact:

- `IGame.SendAsync` remains the state-changing input boundary.
- `IGame.QueryAsync` remains the read-only query boundary.
- `GameRuntime` remains the owner of the dedicated loop thread, mailbox, Rx publication and task completion; `GameSession` remains the hot-swap session wrapper.
- `GameEngine` remains internal and synchronous under the loop.
- Only the game-owner loop mutates game state.
- Commands and queries continue to use the existing FIFO mailbox and batching behavior.
- Unknown command behavior remains `CommandResult.Failed`; unknown query behavior remains `NotSupportedException`.
- Handlers remain synchronous, non-blocking and free of I/O.
- Handlers receive the initiating `Actor`; update handlers receive `FixedStep`.
- Queries return immutable data and receive only the read-only context role.
- Events remain past-tense descriptions of committed state changes.
- Rx continues to handle off-loop event and view delivery.
- The fixed-step clock and timed-operation semantics remain unchanged.
- The engine continues to own publication and event-delivery coordination together with `GameRuntime` as currently split.
- No reflection-based discovery or invocation is used for handler registration or dispatch.

This specification supersedes the earlier architecture statement that command and query dispatch should use feature-grouped switch/handler methods without registries. The new registered-handler architecture is the agreed target for this refactor, with the trade-off recorded in §4.5.

## 9. Acceptance criteria

### Registration and dispatch

- [x] Every migrated command has exactly one registered handler.
- [x] Every migrated query has exactly one registered handler.
- [x] Feature-owned registration methods are invoked by the Core engine composition root during construction.
- [x] Duplicate command and query registrations fail during construction with useful diagnostics naming the message type.
- [x] Duplicate, negative or invalid update order registrations fail during construction with useful diagnostics.
- [x] Missing/unregistered message types produce the defined clear diagnostic at dispatch: `CommandResult.Failed` for commands and `NotSupportedException` for queries.
- [x] Dispatch uses typed generic registration wrappers with no feature-specific switches in `GameEngine` and no reflection-based discovery or invocation.
- [x] Update registration order is explicit, ascending, unique, deterministic, and documented.

### Shared context

- [x] All handler types receive role-appropriate views of the shared context abstraction.
- [x] Query handlers receive only a read-only context with no mutation or event-emission capability.
- [x] Command and update handlers receive mutating context roles with explicit feature capability members approved in Phase 1.
- [x] Handlers do not receive or retain a `GameEngine`, `GameRuntime`, `GameState` or whole mutable state reference.
- [x] Command handlers receive the initiating `Actor`; update handlers receive the fixed-step duration.
- [x] Event capability is collection only; publication and lifecycle controls are not exposed.
- [x] Context capabilities do not bypass engine ownership or scheduling.
- [x] No unnecessary service-locator or dependency-injection infrastructure is introduced.
- [x] A query handler cannot emit events or mutate state through its compile-time context contract.

### Update pipeline

- [x] Update handlers are registered by their owning features with unique explicit order values.
- [x] Update handlers execute only through the dedicated pipeline, never from command/query dispatch.
- [x] Execution order is deterministic, ascending by `order`, with ties rejected and documented.
- [x] The default migration order `100 Operations`, `200 Activities`, `300 Botnet` preserves existing fixed-step behavior.
- [x] The pipeline runs on the game-owner thread and supplies `FixedStep`.
- [x] Fixed-step duration, accumulation, catch-up behavior, random consumption and observable event order remain unchanged.
- [x] Features without ongoing simulation work do not need update handlers.

### Behavior preservation

- [x] Existing command results and rejection behavior are preserved.
- [x] Existing query results are preserved.
- [x] Existing event types and observable event ordering are preserved.
- [x] Existing state transitions are preserved.
- [x] Existing timed operations and simulation behavior are preserved.
- [x] Existing public `IGame` contracts remain unchanged.
- [x] Baseline regression tests from Phase 1 pass throughout migration and at completion.
- [x] A message type is never simultaneously routed by both legacy switch and registry dispatch.

### Cleanup and maintainability

- [x] Feature-specific logic has been removed from `GameEngine`.
- [x] Obsolete partial-class dispatch and simulation implementations have been removed.
- [x] The engine remains responsible for coordination rather than gameplay implementation.
- [x] Tests cover registry validation, command dispatch, query dispatch, missing-handler behavior, context role capabilities and update ordering.
- [x] Relevant architecture documentation reflects the implemented design.

## 10. Verification

The implementation must include focused tests for:

- Registration of multiple feature handlers and duplicate command/query rejection.
- Negative/duplicate/invalid update order rejection.
- Missing handler resolution behavior for both commands and queries.
- Command dispatch, actor propagation and result propagation.
- Query dispatch and immutable result behavior with read-only context role.
- Typed dispatch without reflection or feature switches in `GameEngine`.
- Update pipeline ascending ordering, duplicate rejection and owner-thread execution.
- Shared context capability scoping and event-collection-only behavior.
- Preservation of command, query, event, random-state and simulation behavior during migration (baseline regression suite).

Run the owning test project during each migration phase, followed by the full solution checks:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet test NullByte.slnx
dotnet format NullByte.slnx --verify-no-changes --severity warn
```

Documentation:

- Record this specification's approval and the dispatch-decision trade-off in the accepted architecture proposal when approved, while keeping `Docs/ARCHITECTURE.md` accurate to implemented behavior.
- Update `Docs/ARCHITECTURE.md` when the new architecture is implemented, replacing the earlier "no handler registries" statement with the implemented registered-handler behavior.
- Keep this specification as the implementation target while the refactor is in progress, and update its status when the work is complete.

## 11. Risks and mitigations

- **Hidden ordering dependencies:** Existing partial methods and simulation stages rely on execution order, random draws and event order. Phase 1 must identify these before extraction; the initial update order table (`100/200/300`) and baseline regression tests are mandatory.
- **Oversized shared context:** A context exposing whole game state would become a service locator and defeat feature ownership. It is mitigated by role interfaces, read-only query facade, explicit capability members and the Phase 1 capability approval gate.
- **Feature boundary mismatch:** Some existing methods span multiple features (for example operation completion touching network, player and skills). Phase 1 must document explicit cross-feature capability operations or retained ownership rather than forcing artificial ownership.
- **Behavior changes during extraction:** Moving logic can inadvertently change validation, event order, random consumption or timing. Migration is incremental, each migrated type has only one active dispatch path, and the baseline regression suite must pass each phase.
- **Registration completeness drift:** Replacing a closed switch with registration can leave a message type unregistered. Construction validation covers duplicates/update order; typed dispatch tests and runtime diagnostics cover missing types, and every migrated slice must include a dispatch test.
- **Overengineering / mediator creep:** The registry and pipeline must remain small Core infrastructure, not a general-purpose framework. The acceptance criteria forbid reflection, middleware, generic service resolution and unnecessary DI scaffolding; the first migration slice validates the smallest sufficient design.
