# GameEngine Registered Handler Architecture

**Status:** Draft — awaiting implementation  
**Related issue:** [#358 — Refactor GameEngine to use registered handlers](https://github.com/lycilph/NullByte/issues/358)  
**Owning project:** `NullByte.Core`

## 1. Context and problem

`GameEngine` currently contains multiple responsibilities distributed across partial-class files. These include command dispatch, query handling, gameplay operations and simulation advancement.

Although partial classes divide the source into files, they do not establish independent ownership boundaries. The engine remains responsible for knowing about individual gameplay features and their implementations.

The objective is to move feature-specific execution into registered handlers while retaining `GameEngine` as the central coordinator of the game loop.

The refactor must preserve the existing game-loop, threading, command, query, event and state-ownership contracts.

## 2. Goals

- Reduce the responsibilities and implementation size of `GameEngine`.
- Establish clear ownership of command, query and update behavior within gameplay features.
- Replace direct feature-specific dispatch with explicit handler registration.
- Make handler registration deterministic and validated during engine construction.
- Provide one shared handler context for all handler types.
- Separate simulation updates from command and query dispatch.
- Preserve the existing public `IGame` contract and behavior.
- Allow gameplay features to be migrated incrementally.

## 3. Non-goals

This refactor does not aim to:

- Introduce a general-purpose dependency injection framework.
- Introduce reflection-based handler discovery.
- Introduce a generic message bus or mediator framework.
- Replace the existing command and query contracts.
- Change the game-state ownership or threading model.
- Change gameplay rules, balance, content or progression behavior.
- Introduce a separate project for gameplay features.
- Require one source file or class for every individual command or query.
- Redesign the event or Rx delivery architecture.

## 4. Architectural decisions

The following decisions are agreed and form the target architecture.

| Concern | Decision |
|---|---|
| Registration | Each gameplay feature owns its registration method. |
| Handler context | All handler types receive a shared handler context abstraction. |
| Simulation updates | A separate, explicitly ordered update pipeline executes update handlers. |

### 4.1 GameEngine responsibilities

`GameEngine` remains responsible for:

- Owning and coordinating the game loop.
- Managing the game-owner thread.
- Processing the command and query mailbox.
- Dispatching commands and queries through their respective registries.
- Managing fixed-step timing and simulation scheduling.
- Invoking the update pipeline.
- Coordinating state publication and event emission.
- Completing submitted command and query tasks.

`GameEngine` must not contain feature-specific command, query or simulation implementations.

### 4.2 Command handlers

Command handlers execute state-changing operations for their respective features.

A handler must:

- Handle one or more related command types.
- Validate expected rejection conditions before mutation.
- Modify game state only when invoked on the game-owner thread.
- Return the existing typed command result.
- Collect or emit events through the established game execution mechanism.
- Execute synchronously.
- Perform no I/O and never block.
- Never call back into `IGame` or `GameEngine`.

Ordinary gameplay rejection must continue to use `CommandResult.Rejected`, not exceptions.

Handlers must not expose mutable state to callers.

### 4.3 Query handlers

Query handlers implement read-only access to game information.

A handler must:

- Handle one or more related query types.
- Execute on the game-owner thread through the existing mailbox.
- Return immutable query results.
- Never mutate game state.
- Perform no I/O and never block.
- Never call back into `IGame` or `GameEngine`.

The existing distinction between immutable views and on-demand queries remains unchanged.

### 4.4 Shared handler context

All command, query and update handlers receive the same shared context abstraction.

The context is created and owned by the engine and provides the common capabilities required during handler execution.

Its responsibilities may include access to:

- Authoritative game state and feature state operations.
- Event collection or publication facilities.
- The game clock.
- Deterministic random-state services.
- Other existing Core execution capabilities that handlers genuinely require.

The context must not become a general-purpose service locator.

Constraints:

- Handlers receive the context rather than a `GameEngine` reference.
- The context must not expose engine lifecycle, mailbox or scheduling controls.
- Query execution must remain read-only.
- State mutation must remain restricted to command and update execution on the owner thread.
- The context must not introduce independent state or threading ownership.

The precise context members should be determined during implementation after reviewing the current execution dependencies.

### 4.5 Feature-owned registration

Each gameplay feature provides an explicit registration method.

Feature registration is responsible for registering that feature's:

- Command handlers.
- Query handlers.
- Update handlers, when the feature needs simulation advancement.

The engine composition root invokes each feature's registration method when constructing the handler registry.

The central registry owns the resulting registrations and provides dispatch lookup. It does not own feature-specific registration definitions.

Registration must be explicit and statically discoverable. Reflection scanning and assembly-wide automatic discovery are not permitted.

The registry must validate registrations during construction. At minimum:

- Duplicate command registrations are rejected.
- Duplicate query registrations are rejected.
- Duplicate or invalid update registrations are rejected.
- Missing handlers for dispatched message types produce a clear diagnostic rather than an unexplained runtime failure.

A feature does not need to register an update handler if it has no ongoing simulation work.

### 4.6 Update pipeline

Simulation advancement is handled through a dedicated update pipeline, separate from command and query dispatch.

Features register their update handlers through their feature registration methods.

The pipeline:

- Maintains a deterministic execution order.
- Executes handlers synchronously.
- Supplies the shared handler context and elapsed fixed-step duration.
- Executes only on the game-owner thread.
- Is invoked by the engine as part of normal fixed-step advancement.

Update handlers must not independently schedule work, create background tasks or access mutable state outside the game loop.

The order of update handlers must be explicit and deterministic. The implementation must define how equal ordering values are handled, either by rejecting them or by providing a documented deterministic tie-breaker.

Not every gameplay feature requires an update handler.

## 5. Execution flows

### 5.1 Command execution

1. A caller submits a typed command through `IGame.SendAsync`.
2. The command enters the existing FIFO mailbox.
3. The game loop receives the command on its owner thread.
4. The command dispatcher resolves the registered handler.
5. The handler executes with the shared context.
6. The handler validates and applies its state changes.
7. Events are collected through the existing event mechanism.
8. The engine completes the normal publication and event-emission process.
9. The submitted task receives its command result.

The public submission contract and completion semantics must not change.

### 5.2 Query execution

1. A caller submits a typed query through `IGame.QueryAsync`.
2. The query enters the existing FIFO mailbox.
3. The game loop receives the query on its owner thread.
4. The query dispatcher resolves the registered handler.
5. The handler reads state using the shared context.
6. The handler returns an immutable result.
7. The engine completes the query task using the existing batch semantics.

Queries must not modify state or emit state-changing events.

### 5.3 Simulation update

1. The game loop determines that a fixed step is due.
2. The engine invokes the update pipeline.
3. The pipeline executes registered handlers in deterministic order.
4. Each handler advances its feature's simulation state.
5. Events are collected through the established mechanism.
6. The engine continues normal publication and event delivery.

The refactor must preserve the current fixed-step duration, catch-up limits, timing semantics and observable ordering of gameplay effects.

The exact mapping of existing simulation methods to update handlers must be established through the initial code inventory.

## 6. Feature ownership and organization

Handlers belong to the gameplay feature whose behavior they implement.

Likely feature boundaries include:

- Servers
- Connections
- Programs
- Missions
- Advancements
- Organizations
- Resources
- Discovery

These are starting points, not a requirement to create a handler for every feature or to preserve every current partial-class boundary.

The implementation must inspect the existing Core structure before deciding exact folders and registration class names.

The conceptual organization is:

```text
NullByte.Core/
└── Gameplay/
    ├── GameEngine/
    │   ├── GameEngine
    │   ├── GameHandlerRegistry
    │   ├── GameCommandDispatcher
    │   └── GameUpdatePipeline
    │
    ├── Handlers/
    │   ├── IGameHandlerContext
    │   ├── ICommandHandler
    │   ├── IQueryHandler
    │   └── IGameUpdateHandler
    │
    ├── Servers/
    │   ├── Commands and queries
    │   ├── Handlers
    │   ├── Updates
    │   └── ServerFeatureRegistration
    │
    ├── Connections/
    │   └── ...
    │
    └── Other gameplay features/
        └── ...
```

This structure is illustrative. Actual paths must follow existing naming conventions and avoid unnecessary file or folder movement.

## 7. Migration strategy

The refactor must be incremental and behavior-preserving.

### Phase 1 — Inventory and mapping

- Inspect all `GameEngine.*.cs` partial files.
- Inventory public and internal methods.
- Identify command dispatch, query dispatch, state mutation, simulation advancement, event handling and orchestration responsibilities.
- Map each method to its proposed owner.
- Identify cross-feature dependencies and ordering constraints.
- Record methods that should remain in the engine.

**Deliverable:** An agreed method-to-handler/pipeline mapping before substantial code movement.

### Phase 2 — Handler infrastructure

Introduce:

- Shared handler context abstraction.
- Command handler contract.
- Query handler contract.
- Update handler contract.
- Central handler registry.
- Command and query dispatchers.
- Dedicated update pipeline.
- Registration validation.

The existing game behavior must remain unchanged in this phase.

### Phase 3 — First feature migration

Migrate the server-related command and query behavior into feature-owned handlers.

- Register handlers through server feature registration.
- Route existing dispatch through the registry.
- Preserve public engine-facing contracts where necessary.
- Add focused tests for registration and dispatch.

This phase validates the architecture before wider migration.

### Phase 4 — Remaining feature migrations

Migrate the remaining features in coherent groups.

Suggested order:

1. Connections.
2. Programs.
3. Missions.
4. Advancements.
5. Organizations.
6. Resources.
7. Discovery.

The actual order may be adjusted based on dependencies discovered during Phase 1.

### Phase 5 — Simulation migration

- Identify existing fixed-step simulation responsibilities.
- Extract feature-specific advancement into update handlers.
- Register update handlers through their owning features.
- Establish explicit ordering.
- Verify that existing timing and event semantics remain unchanged.

Simulation migration may proceed alongside feature migration where dependencies permit, but the final pipeline must have one clear owner and ordering contract.

### Phase 6 — Cleanup

- Remove obsolete feature-specific engine partials.
- Remove old dispatch paths.
- Remove temporary forwarding methods where no longer needed.
- Remove duplicate or obsolete orchestration code.
- Update architecture documentation.
- Confirm that no feature-specific implementation remains in `GameEngine`.

## 8. Compatibility and invariants

The following existing contracts must remain intact:

- `IGame.SendAsync` remains the state-changing input boundary.
- `IGame.QueryAsync` remains the read-only query boundary.
- Only the game-owner loop mutates game state.
- Commands and queries continue to use the existing FIFO mailbox and batching behavior.
- Handlers remain synchronous, non-blocking and free of I/O.
- Queries return immutable data.
- Events remain past-tense descriptions of committed state changes.
- Rx continues to handle off-loop event and view delivery.
- The fixed-step clock and timed-operation semantics remain unchanged.
- The engine continues to own publication and event-delivery coordination.

This specification supersedes the earlier architecture statement that command and query dispatch should use feature-grouped switch/handler methods without registries. The new registered-handler architecture is the agreed target for this refactor.

## 9. Acceptance criteria

### Registration and dispatch

- [ ] Every migrated command has exactly one registered handler.
- [ ] Every migrated query has exactly one registered handler.
- [ ] Feature-owned registration methods are invoked by the engine composition root.
- [ ] Duplicate registrations fail during construction with useful diagnostics.
- [ ] Missing handler resolution produces a clear diagnostic.
- [ ] Dispatch no longer depends on feature-specific switches inside `GameEngine`.
- [ ] No reflection-based handler discovery is used.

### Shared context

- [ ] All handler types receive the shared context abstraction.
- [ ] Handlers do not receive or retain a `GameEngine` reference.
- [ ] Context capabilities do not bypass engine ownership or scheduling.
- [ ] Query handlers remain read-only.
- [ ] No unnecessary service-locator or dependency-injection infrastructure is introduced.

### Update pipeline

- [ ] Update handlers are registered by their owning features.
- [ ] Update handlers execute only through the dedicated pipeline.
- [ ] Execution order is deterministic and documented.
- [ ] The pipeline runs on the game-owner thread.
- [ ] Fixed-step duration and catch-up behavior remain unchanged.
- [ ] Features without ongoing simulation work do not need update handlers.

### Behavior preservation

- [ ] Existing command results and rejection behavior are preserved.
- [ ] Existing query results are preserved.
- [ ] Existing event types and observable event ordering are preserved.
- [ ] Existing state transitions are preserved.
- [ ] Existing timed operations and simulation behavior are preserved.
- [ ] Existing public `IGame` contracts remain unchanged.

### Cleanup and maintainability

- [ ] Feature-specific logic has been removed from `GameEngine`.
- [ ] Obsolete partial-class dispatch and simulation implementations have been removed.
- [ ] The engine remains responsible for coordination rather than gameplay implementation.
- [ ] Tests cover registry validation, command dispatch, query dispatch and update ordering.
- [ ] Relevant architecture documentation reflects the implemented design.

## 10. Verification

The implementation must include focused tests for:

- Registration of multiple feature handlers.
- Duplicate command and query registrations.
- Missing handler resolution.
- Command dispatch and result propagation.
- Query dispatch and immutable result behavior.
- Update pipeline ordering.
- Update execution on the game-owner thread.
- Shared context usage.
- Preservation of command, query, event and simulation behavior during migration.

Run the owning test project during each migration phase, followed by the full solution checks:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet test NullByte.slnx
dotnet format NullByte.slnx --verify-no-changes --severity warn
```

Update `Docs/ARCHITECTURE.md` when the new architecture is implemented. Keep this specification as the implementation target while the refactor is in progress, and update its status when the work is complete.

## 11. Risks

- **Hidden ordering dependencies:** Existing partial methods may rely on execution order. Phase 1 must identify these before extraction.
- **Oversized shared context:** The context could accumulate unrelated services. Its interface must remain small and intentional.
- **Feature boundary mismatch:** Some existing methods may span multiple features. The inventory must identify these rather than forcing artificial ownership.
- **Behavior changes during extraction:** Moving logic can inadvertently change validation, event order or timing. Migration should be incremental and covered by regression tests.
- **Overengineering:** The registry and pipeline should remain small Core infrastructure, not become a general-purpose framework.

The implementation should favor the smallest architecture that satisfies these requirements.
