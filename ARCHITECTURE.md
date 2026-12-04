# NullByte Architecture

## Purpose and status

NullByte is being rebuilt as a WPF application. The current repository contains a WPF presentation shell and the first small application-layer slice in `NullByte.Core`: an application-owned terminal session with a small command-dispatch path. It does not yet contain a game domain, game runtime, persistence implementation or scripting runtime.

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

The current solution contains `NullByte`, `NullByte.Core`, `NullByte.Domain`, `NullByte.Content`, `NullByte.ScriptApi`, `Architecture.Tests`, `NullByte.Content.Tests` and `NullByte.Tests`. Domain and ScriptApi are currently dependency-free boundary projects; Content currently contains the first network-definition slice.

## Dependency direction

The intended dependency direction is:

```text
                 ┌─────────────────────┐
                 │   NullByte (WPF)    │
                 └──────────┬──────────┘
                            │
                 ┌──────────▼──────────┐
                 │    NullByte.Core     │
                 └──────┬────────┬─────┘
                        │        │
              ┌─────────▼─┐   ┌──▼────────────────┐
              │  Domain  │   │ Infrastructure     │
              └───────────┘   └─────────┬──────────┘
                                        │
                               ┌────────▼────────┐
                               │     Content     │
                               └─────────────────┘

        Future scripting runtime ─────> ScriptApi
```

This is a responsibility map, not a complete project-reference diagram. Actual references should be kept explicit and tested as projects are added.

- WPF calls application use cases; it does not own game rules.
- Core coordinates use cases and defines ports for external capabilities.
- Domain owns live game state and rules. It must not depend on WPF, Infrastructure, persistence technology or the scripting runtime.
- Content represents authored definitions, not live runtime objects. It must not depend on Domain, Core, WPF or Infrastructure.
- Infrastructure implements application-facing ports and handles external mechanisms such as files, serialization and storage.
- The future scripting runtime references ScriptApi rather than Domain or WPF.

The current compile-time dependency rules are enforced in `Architecture.Tests`:

| Layer | Forbidden dependencies | Allowed direction represented by the rules |
|---|---|---|
| Presentation (`NullByte`) | Domain, Content, ScriptApi | May depend on Core |
| Core | Presentation, Content | May depend on Domain |
| Domain | Presentation, Core, Content, ScriptApi | No dependencies on the other current application layers |
| Content | Presentation, Core, Domain, ScriptApi | Independent authored-content model |
| ScriptApi | Presentation, Core, Domain, Content | Independent public script contract |

These are intentionally negative rules: they prevent dependencies in the wrong direction without requiring projects to reference every layer they are permitted to use. Infrastructure is not yet a project, so its future dependency rules will be added when that boundary is introduced.

The WPF layer should not mutate domain entities directly. It should invoke application operations and display view-model projections.

## WPF presentation

The WPF project is the executable host and presentation layer. Views define presentation; view models expose presentation state and commands. Keep game rules and persistence out of views and view models.

The existing shell uses CommunityToolkit.Mvvm. Continue using MVVM where it makes state and interactions testable, while avoiding unnecessary abstractions for simple presentation behavior. View models should project application state into bindable presentation state; they should not own session behavior or game rules.

Application startup and dependency composition belong at the host boundary. As the application layer is introduced, keep composition explicit and avoid allowing view models to construct infrastructure or domain services directly.

The concrete WPF folder, namespace, view-template and resource-dictionary conventions are documented in [`WPF_CONVENTIONS.md`](WPF_CONVENTIONS.md). Keep this architecture document focused on layer responsibilities and dependency direction; use that guide for presentation organization.

## Domain and state ownership

The future Domain project owns live game concepts, invariants and gameplay rules. It should remain independently testable and free of UI concerns.

When simulation is introduced, define a clear ownership/threading model before allowing asynchronous UI interactions. Do not introduce locks as a substitute for explicit ownership. Time and randomness should be controllable so simulation behavior can be tested deterministically.

## Core application layer

The Core project coordinates player-facing use cases and the lifecycle of a game session. It translates between presentation requests and domain operations, and exposes application-facing state suitable for presentation.

The initial `NullByte.Core.Terminal` slice demonstrates this boundary:

- `TerminalSession` owns the terminal prompt and transcript, accepts submitted commands and coordinates dispatch.
- `ITerminalSession` exposes the session contract, transcript notifications and command-submission operation.
- `ITerminalCommandDispatcher` separates command dispatch from session state; the initial dispatcher supports `help`, `clear` and unknown-command feedback.
- The WPF view model projects output entries into presentation-specific line models and forwards input submission. It does not own command behavior or transcript state.

This is deliberately a small command path, not the game runtime. New game commands should be introduced as application use cases when the relevant domain capabilities exist. Core should not become a second home for domain rules. Keep domain invariants and calculations in Domain; keep filesystem, serialization and external APIs in Infrastructure.

## Content model and loading

`NullByte.Content` is the model for authored game definitions, including network/server configuration, progression, narrative discoveries and narrative events. The initial network slice defines servers and undirected server connections, with validation for server values, unique hostnames and ports, valid endpoints, self-links and duplicate undirected links. Progression, narrative, content schema/versioning and loading are not implemented yet.

Content definitions are not live game entities and must not double as save-game models. The application boundary maps definitions into runtime state. Infrastructure locates and reads files and deserializes them into Content types; it reports I/O and loading failures. The content model owns validation of structure and internal consistency.

A future content editor should reference Content and its validation facilities, not Domain or the running game host.

## Persistence

Persistence belongs in Infrastructure, behind application-facing contracts. Save data should be a versioned representation independent of the live runtime object graph. Loading reconstructs runtime state; it should not deserialize arbitrary live services, view models, threads or running processes.

Keep authored-content loading separate from save-game persistence. They have different schemas, versioning and lifecycle concerns.

## Script API and runtime

`NullByte.ScriptApi` is a narrow public contract for player scripts. It may contain script-facing interfaces, DTOs, value types, enums, result types and required metadata. It must not expose internal Domain entities, application services, WPF types, Infrastructure types or arbitrary host objects.

The assembly currently contains only the empty `IScriptApi` marker interface. This establishes the public contract boundary without guessing at script operations before the scripting runtime and its first use cases are designed. The future application adapter will implement the contract and translate calls into application/domain operations. The scripting runtime should compile against ScriptApi and explicitly approved framework references, not Domain.

**Security qualification:** a separate assembly creates a useful compile-time/API boundary; it is not a security sandbox. Runtime restrictions, host-object exposure, resource limits and failure containment require separate design and tests. In-process .NET code must not be treated as safe for determined attackers merely because its API assembly is small.

## External integrations

The VS Code extension is retained as a separate tool and is not part of the initial .NET solution. Reconnect it only after the new application and protocol boundaries exist.

Future editor/game communication should cross an explicit application-facing protocol boundary. External tools must not receive direct access to mutable domain objects.

## Testing

Tests are split by responsibility: `NullByte.Tests` covers the WPF/application slice, `Architecture.Tests` enforces project boundaries, and `NullByte.Content.Tests` covers pure content validation. `Architecture.Tests` uses the [ArchUnitNET](https://github.com/TNG/ArchUnitNET) framework to express and verify compile-time dependency rules between assemblies. Keep content tests independent of WPF and runtime projects.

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
