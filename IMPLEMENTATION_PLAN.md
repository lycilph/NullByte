# NullByte Implementation Plan

**Status:** Active plan — milestone scope and acceptance criteria are agreed before implementation.

This document records the agreed direction for rebuilding NullByte around a WPF application. It covers the repository reset, target architecture, and an incremental implementation roadmap.

## 1. Goals and constraints

- Replace the console host with a WPF application; the console is not a future alternative host.
- Treat the existing implementation as a behavioural and design reference, not as a code dependency.
- Keep the new implementation independent of legacy runtime assemblies and namespaces.
- Prefer a deliberately designed architecture over mechanically porting the old project structure.
- Build in small, testable increments, with explicit acceptance criteria for each step.
- Preserve useful design material and authored content even when the old implementation projects are removed.
- Treat game content definitions as a first-class architectural concern, separate from live game state and runtime behaviour.

## 2. Branch strategy

- **`Version0_8`** is the preserved release/reference baseline.
- **`master`** is the development line for the new implementation.
- Future `VersionX_Y` branches represent release snapshots.
- Do not routinely merge the legacy implementation into the new development line. Inspect it when needed and selectively reimplement behaviour.
- Use feature branches for substantial changes. Do not merge to `master` without explicit approval.

At the time this plan was drafted, `Version0_8` and `master` pointed to the same commit. The first cleanup on `master` establishes their separation; `Version0_8` must remain unchanged.

## 3. Repository cleanup

**Historical record:** This section describes the completed M0 cleanup and the initial repository baseline. Statements about the solution containing only the WPF application and its starter test project apply to that point in the rebuild, not to the current solution. Later milestones introduced the additional architectural and test projects described in Section 4 and `ARCHITECTURE.md`.

### 3.1 Keep

- **`NullByte/`** — the WPF application. The more developed WPF shell from `feature/wpf-host-first-steps` is the intended starting point; bring its useful views, view models, navigation and application setup into the new development line deliberately rather than merging the branch wholesale.
- **`NullByte.slnx`** — simplify to the WPF application initially, then add new projects as their boundaries are established.
- **`.github/`**, **`.gitignore`**, **`.gitattributes`**, **`global.json`** and **`Scripts/check-formatting.ps1`** — retain and adapt build/CI configuration as needed.
- **`NullByte.vscode/`** — preserve as a separate tool, outside the initial .NET solution. Its integration will be revisited after the new game and protocol boundaries exist.
- Design/reference documents: `NullByte Game Design Document.md`, `NARRATIVE.md`, `AIPromptsTemplate.md`, and useful material in `wiki/`.

### 3.2 Remove from the new development line

Remove the legacy runtime projects and their tests from the solution and working tree:

- `NullByte.ConsoleUI`
- `NullByte.Scripting`
- `NullByte.Shell`
- `NullByte.Editor`
- `NullByte.Tools`
- Their corresponding test projects

Keep the old content implementation and editor source out of the cleaned baseline. The existing `NullByte.Content` code is a reference for the redesigned project, not something to carry forward wholesale. The new `NullByte.Content` project will be created early as part of the target architecture. Keep `NullByte.ContentEditor` and its tests out of the initial solution; preserve the editor source for a later redesign against the new content model.

Preserve authored JSON content (network, progression, narrative discoveries and narrative events) as data/reference material, separate from old loaders, serializers and Core dependencies. Reintroduce and adapt this data through the new content model.

### 3.3 Documentation and build cleanup

Update `README.md`, `ARCHITECTURE.md`, `CODEBASE.md`, `DEVELOPMENT.md`, `DECISIONS.md` and `ROADMAP.md` so they describe the new direction. Historical decisions may be retained when clearly labelled as legacy context.

At the M0 baseline, the solution contained only the WPF application as a .NET project. CI validated that baseline and the tests available at the time.

### 3.4 M0 cleanup acceptance criteria

1. `Version0_8` remained unchanged.
2. `master` had the WPF application as its only initial .NET project.
3. No references to removed legacy runtime projects remained in the solution or build configuration.
4. Authored content and useful design/reference material were preserved.
5. The WPF application built and launched.
6. CI validated the new baseline.
7. Repository documentation described the new starting point.

## 4. Target architecture

The initial project set is intentionally small:

| Project | Responsibility |
|---|---|
| `NullByte` | WPF executable, presentation, views, view models, navigation and composition root |
| `NullByte.Core` | Use cases, application lifecycle, orchestration and application-facing state |
| `NullByte.Domain` | Game state, entities, rules, domain services and simulation |
| `NullByte.Content` | Game content definitions, schema types, validation and content-specific contracts; independent of live runtime state |
| `NullByte.ScriptApi` | Small, stable public contract exposed to scripts; no dependency on Domain, WPF or Infrastructure |
| `NullByte.Infrastructure` | Persistence, filesystem, content loading and external integrations |

The core projects above are intentional architectural boundaries. A separate content editor and scripting runtime can be introduced later.

### 4.1 Dependency direction

- WPF (`NullByte`) calls application use cases.
- Core depends on Domain and defines ports/contracts for external capabilities. Core must not reference Content; Infrastructure maps validated content definitions into runtime representations owned by Core.
- Domain owns live game state and rules. It should not depend on WPF, Infrastructure, persistence technology or the scripting runtime. Keep it independent of content-file formats; translate content definitions into runtime state through explicit factories/mapping at the application boundary.
- Content is a definition model, not a second runtime model. It must not depend on Domain, Core, WPF or Infrastructure. This keeps authored content and validation usable by tools without loading the game runtime.
- Infrastructure implements application-facing loading and persistence contracts, uses Content types to deserialize and validate authored content, and is composed at application startup.
- The script runtime, when introduced, references `NullByte.ScriptApi`, not Domain or the WPF application.

The WPF layer should not mutate domain entities directly. It should request actions through application-facing operations and display view-model projections.

### 4.2 Content assembly — establish upfront

A dedicated `NullByte.Content` assembly is an early architectural foundation. Establish it during the initial architecture setup rather than introducing content definitions as part of the runtime domain model or postponing the project until the editor is rebuilt.

Its responsibility is to represent authored game content independently of a running game. It should contain:

- Strongly typed definitions for content such as network/server configuration, progression, narrative discoveries and narrative events.
- Content schema/version information and content-specific validation rules.
- Immutable or otherwise safely shareable definition types and small supporting value types.
- Contracts/types needed to represent a loaded content set, where those are genuinely content concerns.

It should not contain live player/server state, gameplay execution logic, WPF/editor view models, filesystem access or persistence of a running save game. It must not reference Domain or Core. In particular, avoid making runtime entities double as JSON/content DTOs. The application boundary should translate definitions into runtime objects through explicit creation/mapping logic.

`NullByte.Infrastructure` will own the mechanics of locating and reading content files and deserializing them into `NullByte.Content` types. Validation of the content's structure and internal consistency belongs with the content model; Infrastructure reports loading and I/O failures. The future content editor should reference `NullByte.Content` (and its validation facilities), not Domain or the game host.

The existing content project is a useful reference for the value of this separation, but its implementation should be reviewed and redesigned rather than copied blindly.


### 4.3 Progression and narrative content

Progression and narrative are authored in NullByte.Content, independently of live game state. Content definitions include milestones, capabilities, systems, programs, messages, discoveries, dialogue entries/nodes/replies and a shared typed condition model. Conditions are composable but context-restricted: each definition type declares which condition forms it accepts. This is a deliberately small declarative model, not a general-purpose scripting language or quest engine.

The dependency rule from Section 4.1 is important here: neither Domain nor Core references Content. Infrastructure loads and validates Content, then maps it into runtime representations owned by the application boundary. Core evaluates those runtime representations against Domain/application state. This keeps the established architecture tests meaningful and prevents authored-content types from leaking into gameplay state.

Gameplay/application code publishes typed **facts** after successful outcomes. Facts describe occurrences, not persistent state. Their vocabulary and payload schemas are declared centrally; each fact carries only the fields needed by content matching and message placeholders. Content maps facts to milestones and narrative consequences. Facts themselves are not stored as an event log; durable consequences such as completed milestone IDs, owned program IDs, discoveries read, dialogue completion/choices and message delivery are persisted as appropriate. Do not introduce a generic event bus.

Milestones are initially fact-triggered, with optional payload matching. Defer condition-triggered milestones until a concrete use case requires them. Shared conditions still support aggregate availability for capabilities and narrative/dialogue. Capability availability is derived from milestone/program state. Programs remain owned tools, and for the initial design their effects are expressed through capability grants; commands and gameplay mechanics check capabilities, not program ownership directly. Systems group capabilities, and any capability map is a derived read model. Command requirements and command lists come from the command registry rather than duplicated authored lists.

Core processes facts through focused progression and narrative components. Newly eligible messages and scene notices are presentation-neutral delivery items. They are queued while the triggering command runs and presented only after that command completes, preserving command output ordering. A message is not considered delivered merely because it became eligible; delivery acknowledgement belongs at the host/presentation boundary. The precise retry and lifecycle behavior is to be designed with the application lifecycle.

Discoveries are independent narrative definitions and may be associated with virtual files. Only the relevant successful player interaction records a discovery. Dialogue remains graph-based; choices are persisted only when a conversation completes, and interrupted conversations do not commit incomplete choices.

Authored content carries an explicit format version and uses ordered, tested migrations when the schema changes. This is separate from save-game versioning and migration. Follow the versioned migration approach used for legacy save games: migrate supported older content versions explicitly to the current schema, preserve stable IDs where possible, and provide explicit mappings for intentional ID changes.

Freeplay semantics remain undecided beyond keeping game-mode policy out of the condition evaluator. Prestige persistence is also undecided and must be investigated when prestige is designed. Fact-processing threading/ownership and detailed delivery retry semantics are deferred to the runtime lifecycle design.

### 4.4 Script API assembly — establish upfront

A dedicated `NullByte.ScriptApi` assembly is an early architectural foundation, not a later scripting detail. Establish its project and dependency rules during the initial architecture setup, before implementing the scripting runtime.

Its purpose is to define the narrow, intentional surface that user scripts can see. It should contain only the public contracts and supporting types needed by scripts, for example:

- Script-facing interfaces/facades such as the top-level game API.
- Small DTOs and value types returned to or accepted from scripts.
- Script-facing enums, result types and documented exceptions.
- Attributes or metadata required by the script API, if needed.

It must not expose internal Domain entities, application services, WPF types, Infrastructure types, arbitrary service-provider access or general host objects. Avoid returning mutable internal objects; use explicit operations and stable data-transfer types.

The application layer (or a dedicated adapter within the application boundary) should implement the script-facing contracts and translate calls into application/domain operations. The scripting runtime should compile and execute scripts against the ScriptApi assembly only, in addition to the explicitly approved framework references required by the runtime.

**Security qualification:** a separate assembly creates a narrower compile-time/API boundary and makes reference allow-listing easier, but assembly separation alone is not a security sandbox. Runtime restrictions, host-object exposure, resource limits and containment still require their own design and tests. In-process .NET code should not be treated as safely sandboxed merely because it references a small API assembly.

## 5. Implementation roadmap

Milestones are outcomes, not fixed estimates. Break each into small implementation steps with tests and acceptance criteria before starting it.

### M0 — Repository reset

- Preserve `Version0_8`.
- Clean `master` as described above.
- Bring across the useful WPF shell work from `feature/wpf-host-first-steps`.
- Establish a clean build and CI baseline.
- Update repository documentation.

**Outcome:** a clean, runnable WPF starting point.

### M1 — WPF application foundation

**Status: Completed**

- Establish the application shell, main window and navigation.
- Set MVVM conventions and view/view-model composition.
- Establish styles, themes and resource dictionaries.
- Define view-model and navigation lifetimes.
- Establish application startup, shutdown and error handling.
- Add dependency injection only to the extent it helps composition remain explicit and testable.

**Outcome:** a functioning WPF shell with no game-runtime dependency.

### M1.5 — Application settings and terminal foundation

**Status: Completed**

- Add a Settings page reachable from a Settings item at the bottom of the main menu, using a Lucide cog icon.
- Introduce an application theme setting with Light and Dark options; retain the green accent as part of the NullByte visual identity.
- Make theme changes apply immediately across the application, including MahApps.Metro window chrome and shared application styles.
- Show a short WPF startup sequence by default, combining the legacy boot-message sequence and NullByte identity with a restrained animated digital-rain backdrop. Keep the sequence presentation-only and independently test its ordered status progression.
- Persist a user setting to skip the startup animation; when disabled, show the main shell directly.
- Persist the selected theme in a small user-level settings file and restore it during startup. Default to Dark when no usable preference exists.
- Keep theme selection and persistence behind application-owned services; the view model must not manipulate WPF resource dictionaries directly.
- Establish the central terminal surface in the main view, using the Version0_8 console as a visual reference rather than a code dependency.
- Use a compact monospace presentation, green terminal output, a distinct narrative/system text treatment, a session header, scrollable output history and a command prompt.
- Introduce the first minimal `NullByte.Core` project and place terminal session state there, not in the WPF view model.
- Let the application-owned terminal session expose its prompt, transcript and semantic output entries; keep the view model as a bindable projection of that state.
- Add an input field with Enter-to-submit and route submissions through the view model to the Core-owned terminal session.
- Introduce a small command-dispatch contract and initial `help` and `clear` commands, with explicit feedback for unknown commands. This demonstrates the application boundary; it is not the game command system.
- Keep command history, tab completion, asynchronous execution, game-state access, progress panels and full-screen terminal modes out of this slice.
- Add tests for default settings, persistence round-trips, invalid settings-file fallback, terminal session behavior, command dispatch, transcript clearing and the view-model input path.

**Outcome:** users can switch between Light and Dark themes, and their choice is retained across application restarts. The main game area has the visual foundation of the NullByte terminal, and the terminal accepts simple commands through an application-owned session and dispatcher. It is not yet connected to a game runtime or game commands. This milestone deliberately does not introduce a general-purpose settings framework.

**Completion note:** M1, M1.5, M2, M3 and M4 are complete and merged to `master`. The M4 application integration was merged in PR #103.

### M2 — Architectural contracts, Content and ScriptApi boundaries

**Status: Completed**

- Establish `NullByte.Domain`, `NullByte.Content` and `NullByte.ScriptApi` as separate architectural projects, with no unnecessary project dependencies.
- Add the initial network content definitions for servers and undirected connections. Keep this first content slice deliberately limited to the network.
- Add intrinsic network validation for required and unique hostnames, server values, ports, valid connection endpoints, self-connections and duplicate undirected connections.
- Add focused `NullByte.Content.Tests` coverage for the network validator.
- Establish the minimal, dependency-free `IScriptApi` marker contract without designing script operations before the scripting runtime has concrete use cases.
- Define and automate the current project dependency restrictions across Presentation, Core, Domain, Content and ScriptApi in `Architecture.Tests`.
- Document the test naming convention `MethodName_StateUnderTest_ExpectedBehavior` and the project-local `Infrastructure/` convention; reorganize existing test setup accordingly.
- Update the architecture, codebase, development and roadmap documentation to reflect the implemented boundaries and current scope.

**Scope clarification:** M2 established architectural boundaries without introducing gameplay/runtime behavior. The initial Content model included network, server and connection definitions. A subsequent content-foundation increment adds a shared condition AST plus progression definitions for capabilities, systems, fact-triggered milestones and programs, with structural and cross-reference validation. Program definitions describe price, optional purchase conditions and capability grants; ownership and effective capability state remain runtime concerns. These remain authored definitions only; no runtime progression behavior, content loading, serialization, schema migration or mapping into runtime state is introduced. Narrative definitions remain future work. The Domain project remains an architectural boundary rather than a game model. ScriptApi remains a marker contract rather than a functional scripting API.

**Verification:** the solution's CI workflow is green for the completed M2 changes.

**Outcome:** the initial architectural boundaries are established and guarded by automated tests, providing a stable foundation for the Domain model in M3.

### M3 — Domain foundation

**Status: Completed and merged to `master`.**

- Introduce `GameState` as the aggregate root owning one `Player` and one `Network`.
- Keep the player's balance as a non-negative `decimal` property on `Player`, with `AddMoney` and `TrySubtractMoney` operations. Do not introduce a money value object.
- Introduce `Server` runtime state with immutable `ServerId`, mutable hostname, money limits, security, RAM and root-access state.
- Make `Network` own servers, hostname lookup/uniqueness and symmetric undirected connections. Keep IDs separate from hostnames.
- Add `NullByte.Domain.Tests` for player balance operations, server invariants, network operations and aggregate ownership.
- Keep Domain independent of WPF, Core, Content, ScriptApi and persistence.
- Pass time-dependent values explicitly (the game-state creation timestamp is supplied by its caller) rather than reading the system clock inside Domain. Defer a random-source abstraction until an actual random gameplay operation exists; no randomness is needed by this foundation.
- Do not introduce additional player resource types until a concrete gameplay requirement establishes their meaning and invariants.

**Outcome:** a small, independently testable runtime domain model. No game lifecycle, simulation loop, content mapping or persistence is included.

### M4 — Application layer and lifecycle

**Status: Completed and merged to `master`.**

- Extend `NullByte.Core` beyond the initial M1.5 terminal-session and command-dispatch slice.
- Establish the game-time foundation using a monotonic `TimeProvider` source. The clock tracks elapsed game time and supports stopped, running and paused states; paused time is excluded. Its `SpeedMultiplier` defaults to `1.0`, allows zero to freeze game-time advancement, and applies changes prospectively without losing elapsed time; negative and non-finite values are rejected.
- Use a fixed simulation timestep. Accumulate elapsed game time, expose the number of complete steps available, and retain the fractional remainder between updates.
- Keep clock measurement and timestep accumulation separate from simulation execution. The application loop coordinates lifecycle and invokes `Domain.Simulation.IGameSimulation.Advance` with the current `GameState` and explicit fixed duration.
- Do not catch up time spent paused or while the application is closed. Offline progression is not part of this milestone unless explicitly designed later.
- Implement new-game creation, reset, pause/resume and simulation advancement.
- Establish the player-action application boundary: intention-specific Core use cases execute live-state operations on the game thread and return immutable results/read models; mutable Domain objects never cross into Presentation.
- Keep the boundary narrow; do not introduce a generic command bus, event bus or handler framework without a demonstrated need. Add concrete use cases alongside the Domain behavior they require in M6 rather than creating placeholders.
- Give mutable game state one owner on a dedicated Core game thread. Install a custom synchronization context and drain a bounded callback batch on each tick so asynchronous operations can resume on the owner thread without starving simulation.
- Expose asynchronous cross-thread invocation through `IGameThread`; do not provide blocking cross-thread dispatch. Stateful APIs must verify game-thread access, especially after code opts out of context capture with `ConfigureAwait(false)`.
- Provide a game-time delay scheduler for asynchronous scripts. Async work yields cooperatively; CPU-bound scripts still block the game thread and will need execution budgets/cancellation.

**Implemented foundation and application integration:** `GameClock` (including adjustable speed), `FixedTimestepAccumulator`, `FixedStepSimulation`, and the dedicated `Simulation.GameLoop` are in place. The game loop owns a background thread, installs `GameSynchronizationContext`, exposes `IGameThread.InvokeAsync`, and pumps a game-time delay scheduler. `Core.GameSessions.GameSession` now owns the active `GameState`, clock and loop; it creates and resets state on the game thread, exposes immutable snapshots, and supports pause, resume and speed control. The WPF composition root starts a new game automatically and disposes the session during application shutdown. The initial state has 1,000 player money and a rooted 8 GB `home` server. Tests cover the lifecycle, fixed-step backlog, thread affinity, asynchronous continuations, batching and shutdown. The fixed-step callback now invokes the Domain simulation entry point on the game thread, with an integration test verifying the supplied duration and thread affinity. The initial Domain coordinator deliberately contains no gameplay systems yet; loading the broader authored network remains outstanding. The application boundary for player actions is now documented; concrete use cases are deferred until the corresponding gameplay behavior is implemented in M6.

**Outcome:** the game can be created and controlled without the UI depending on internal domain objects.

### M5 — Persistence and infrastructure

**Status: Completed and merged to `master`.**

M5 delivered versioned local save/load, atomic file storage, session integration and developer diagnostics, plus independently loaded and validated authored network/progression content. Both save and content formats are at v1. Their version dispatchers reject unsupported versions; no historical schemas existed during M5, so no migration transformations were needed or introduced. Content manifest paths and metadata are validated, including rejection of symbolic links/reparse points within the configured content directory.

**Objective:** establish reliable, versioned save-game persistence and independently loadable authored content without weakening the existing project boundaries or allowing infrastructure concerns into Domain.

M5 has two related but independently testable workstreams:

1. Save-game persistence: capture the current runtime state, store it in a versioned format, and reconstruct it safely.
2. Authored-content loading: discover, deserialize, version-check and validate the existing Content definitions independently of a running game.

The workstreams share the Infrastructure project but must retain separate schemas, version numbers, migration pipelines, diagnostics and tests.

#### 5.1 Infrastructure project and boundaries

- Add `NullByte.Infrastructure` to the solution.
- Keep Domain independent of Infrastructure, filesystem APIs, JSON serialization and save DTOs.
- Keep Core independent of Infrastructure and Content. Core owns application-facing contracts and application-level state representations; Infrastructure implements external mechanisms.
- Infrastructure may reference Core and Content to implement Core contracts and load authored definitions. It must not become a dependency of Domain.
- Compose Infrastructure implementations in the WPF composition root. Do not resolve infrastructure services from view models.
- Add `NullByte.Infrastructure.Tests` for serialization, migration, file-storage and content-loading behavior.
- Add or update Architecture.Tests to enforce the intended project references and prevent Infrastructure dependencies from leaking into Domain or Presentation.

**Acceptance criteria**
- The new project is included in the solution and builds.
- Dependency rules are explicit and automatically tested.
- Core and Domain remain usable in tests without filesystem access or Infrastructure.

#### 5.2 Save model and state capture

- Define an immutable, application-facing save snapshot in Core, separate from Domain entities and from the serialized file DTOs.
- Capture the complete mutable state that exists in the current runtime: player money; server IDs, hostnames, money limits, security values, RAM and root access; and network connections.
- Preserve stable server IDs and the original game creation timestamp.
- Persist elapsed game time and the speed multiplier. A loaded session resumes in the running state; paused/running process state and wall-clock downtime are not persisted.
- Keep the save representation explicit. Do not serialize `GameState`, `Player`, `Network`, `Server`, `GameSession`, clocks, threads, services or view models directly.
- Capture and reconstruct live state on the game thread. Validate the complete candidate state before replacing the active state.

**Acceptance criteria**
- Save snapshots contain all current mutable runtime state and no live runtime objects.
- Capture and reconstruction preserve server identity, hostnames, connection topology, balances, server values, game creation time and elapsed game time.
- Invalid data cannot leave the active session partially replaced.

#### 5.3 Versioned save format and serialization

- Define an explicit save-file envelope with a schema version and a payload.
- Introduce the initial supported save schema (version 1) and explicit serialization options, including stable enum/value handling where relevant.
- Keep serialized DTOs and JSON concerns in Infrastructure; map between those DTOs and the Core save snapshot.
- Use deterministic, documented file naming and a user-data storage location. Keep the storage location behind an Infrastructure abstraction so tests can use temporary directories.
- Make writes resilient: write to a temporary file, flush/close it, then replace or move it into place so an interrupted write does not destroy the last valid save.
- Report missing files, access failures, malformed JSON and invalid payloads as actionable errors; do not silently create a new game when an explicit load fails.

**Acceptance criteria**
- A valid save can be written and read back with equivalent application state.
- A failed or interrupted write does not corrupt an existing valid save.
- Missing, malformed and inaccessible files produce distinguishable, useful failures.

#### 5.4 Save format versioning and compatibility

- Validate the save envelope/version before deserializing or mapping the payload.
- Keep an explicit version-dispatch boundary. Version 1 is the initial save schema; no historical save schema exists to migrate. Do not add migration transformations until a real older schema needs support.
- When historical save formats are introduced, add ordered, deterministic transformations and representative fixtures for every supported source version.
- Reject unsupported future and legacy versions with explicit diagnostics; do not silently reinterpret unknown data or invent defaults for required state.
- Keep save versioning and any future migrations independent from authored-content versioning and migrations.

**Acceptance criteria**
- Current v1 save files load without migration.
- Missing and unsupported legacy/future versions fail clearly before payload deserialization.
- When a historical save schema is introduced and supported, its migration has a deterministic fixture-based test and produces the current DTO shape.
- Invalid payloads fail clearly and leave the active game untouched.

#### 5.5 Save/load application integration

- Define intention-specific Core operations for saving and loading; do not introduce a generic repository or command framework without a concrete need.
- Implement an Infrastructure-backed save-store contract using the Core save snapshot.
- Execute snapshot capture and state replacement on the game thread through the existing invocation boundary.
- On load, construct and validate a complete replacement state before swapping it into the session.
- Restore elapsed game time and speed multiplier, then resume the restored session in the running state.
- Preserve the existing start-new-game behavior when no explicit load is requested. Do not silently fall back to a new game after a requested load fails.
- Provide a developer-only WPF diagnostic panel in Debug builds with explicit save/load controls, operation status and the snapshot metadata needed to verify persistence. Do not expose these controls in Release builds or change startup behavior.
- Keep automatic saves, save slots, cloud synchronization, autosave scheduling and offline progression out of M5 unless a concrete requirement is agreed separately.

The current M5 implementation does not bind loaded authored content to a running `GameSession`. Consequently, it does not yet persist or compare content identity during save/load. When a later milestone introduces that binding, save metadata must record the active `contentId` and `contentVersion`; loading must compare both against the content set selected for the new session before replacing active state. A mismatch must fail clearly and leave the active session untouched. The save must not store the content `formatVersion` as a substitute for this identity.

**Acceptance criteria**
- An integration test can start a game, mutate its state through a test seam, save, stop/recreate the session, load and verify equivalent state.
- Save/load operations do not access mutable Domain state from the WPF or Infrastructure thread.
- Debug builds expose working save/load diagnostic controls and useful operation/snapshot feedback; Release builds omit the panel.
- Failed loads leave the current session unchanged.
- Existing new-game, reset, pause/resume, speed and shutdown tests continue to pass.

#### 5.6 Authored-content file format and loading

- Add explicit content-format version metadata independently of the save schema.
- Give each authored content set a stable `contentId` and a manually maintained `contentVersion` in addition to the integer `formatVersion`. The format version describes the manifest/document structure; the content version identifies the authored content revision. These values must not be conflated.
- Define a root content-set/manifest representation for the authored definition types that exist at the start of M5: network and progression, including their shared condition definitions. The manifest therefore carries `formatVersion`, `contentId`, `contentVersion`, and the document references.
- Support loading the content set from a configured content directory, with deterministic file discovery and clear rules for required and optional files.
- Deserialize into the existing `NullByte.Content` definition types. Do not reuse Domain entities or save DTOs as content models.
- Run the existing Content validators after deserialization and aggregate diagnostics with a stable code, source file and definition path.
- Fail the content load as a whole when required files are missing, malformed, incompatible or invalid; do not expose a partially loaded content set.
- Keep narrative definitions, the content editor and conversion of the legacy `Version0_8` content corpus out of M5 unless separately agreed.

**Acceptance criteria**
- A valid authored content set loads into Content definitions without creating or mutating a GameState.
- Network and progression validation runs as part of loading.
- Malformed JSON, missing required files, duplicate/invalid definitions and incompatible content versions produce actionable diagnostics.
- Content-loading tests do not reference WPF or Domain.

#### 5.7 Content migrations and loading diagnostics

- Keep content format version handling separate from save migrations and explicit at the loader boundary.
- Version 1 is the initial content format; there are no historical content formats to migrate. Do not introduce a generic migration framework until a real older format exists.
- Report missing, unsupported legacy and unsupported future format versions distinctly.
- When a historical format is introduced, add ordered, deterministic migration steps to the current definition model, with focused fixtures and tests for each supported source version.
- Validate manifest identity metadata and referenced paths before reading documents. Reject rooted paths, traversal and paths that resolve outside the configured content directory.
- Continue loading independent documents far enough to aggregate diagnostics, but never return a partially valid content set.
- Keep structural and cross-reference validation in Content; keep file discovery, deserialization, version dispatch and I/O diagnostics in Infrastructure.

**Acceptance criteria**
- Current v1 content loads without migration.
- Missing, unsupported legacy and unsupported future format versions produce distinct actionable diagnostics.
- Invalid metadata, malformed documents, missing files and unsafe paths are covered by focused tests.
- A future supported older content version must have a migration test before it is accepted.
- Unsupported versions and invalid content fail without returning a partial content set.
- Save and content migration tests remain independent.

#### 5.8 Recommended implementation sequence

Implement M5 in small increments, keeping each change independently testable:

1. **Infrastructure boundary:** add the project, references, architecture rules and test project.
2. **Core save contract:** define immutable save snapshot types and game-thread capture/reconstruction seams; test them without Infrastructure.
3. **Save schema v1:** define serialized DTOs, envelope, JSON options and explicit snapshot mapping; add serialization round-trip tests.
4. **Local storage:** implement deterministic paths, temporary-file writes and replacement semantics; test missing files, permissions and interrupted writes using temporary directories.
5. **Save version handling:** introduce the version dispatcher and current/unsupported-version fixtures. Defer transformation steps until a historical save schema exists.
6. **Session integration:** expose save/load use cases, compose the store in WPF, and verify state restoration and failure atomicity across fresh sessions.
7. **Content loading:** define the content manifest and format version, then implement deterministic discovery, deserialization, validation and diagnostics.
8. **Content loading hardening:** validate manifest metadata and file references, distinguish unsupported format-version cases, expand malformed/invalid fixture coverage, verify architecture boundaries and run full CI. Defer actual migration steps until a historical content format exists.

Do not start content loading by coupling it to the save pipeline. It can be developed after the Infrastructure foundation exists, but its schema and migration tests should remain separate throughout.

#### 5.9 M5 verification and completion

- Add Core tests for save snapshot capture, reconstruction, session integration and failure atomicity.
- Add Infrastructure tests for save serialization, storage behavior, migration pipelines, content discovery, deserialization and diagnostics.
- Extend Content tests only for definition validation or content-specific rules; do not move file-system tests into Content.Tests.
- Extend Architecture.Tests for the final project dependency graph.
- Run the full solution test suite, build and formatting checks; verify CI is green.
- Update `ARCHITECTURE.md` and `CODEBASE.md` to describe the implemented Infrastructure responsibilities and actual file locations. Update this plan and the roadmap only when the implementation is merged.

**M5 completion criteria**
1. A game can be saved to a versioned local file and restored in a fresh session with equivalent current runtime state.
2. Save format version handling is explicit and tested. Historical migration transformations are added only when an older save schema exists, with deterministic fixture-based tests.
3. Save failures and load failures are reported clearly; failed loads do not damage the active session.
4. Authored network and progression content can be loaded and validated independently of live game state.
5. Content format versioning and migrations are separate from save-game versioning and migrations. Content identity/version is a separate compatibility concern and will be persisted with saves when authored content is bound to a game session.
6. Infrastructure is implemented behind the agreed boundaries, with automated architecture tests.
7. Full build, tests, formatting checks and CI pass.

**Explicitly not part of M5:** gameplay mechanics, mapping new authored networks into active gameplay, narrative content definitions, the content editor, legacy content conversion, autosave, multiple save slots, cloud saves, offline progression, scripting and external editor integration. These can be reconsidered in the milestones where they become necessary.

**Outcome:** the current game can be saved and restored reliably, and authored network/progression content can be loaded, versioned and validated independently of the live runtime.

### M5.5 — Runtime and session readiness

**Status:** In progress on PR #117. M5.5.1 and M5.5.2 are implemented; M5.5.3 is implemented on the feature branch and awaiting validation. M5.5.4 remains.

**Objective:** Close the runtime/session gaps that should be resolved before M6 introduces gameplay operations: safe asynchronous shutdown, controlled game-thread ownership, content-bound sessions and save compatibility, and consistent simulation scheduling semantics.

#### 5.5.1 Session lifecycle and shutdown

- Make IGameSession asynchronously disposable and make disposal idempotent.
- Coordinate WPF window closing with awaited service-provider disposal; do not synchronously block the UI thread while stopping the game loop.
- Reject new session operations once disposal begins and await loop shutdown.
- Cover disposal, repeated disposal and post-disposal use.

**Acceptance criteria**
- Application shutdown awaits session shutdown without synchronously blocking the WPF dispatcher.
- Disposal is idempotent and subsequent operations fail predictably.

#### 5.5.2 Game-state execution boundary

- Keep the dedicated game loop and its arbitrary callback invocation contract internal to Core.
- Keep mutable Domain state owned by the game thread; expose immutable snapshots and intention-specific application operations.
- Do not expose a public generic callback API or introduce a generic command bus.

**Acceptance criteria**
- Presentation and Infrastructure cannot depend on the internal game-thread invocation contract.
- Game-thread behavior remains covered by Core tests.

#### 5.5.3 Content-bound sessions and save compatibility

- Define Core-owned immutable runtime content definitions and an IGameRuntimeContentProvider port. Core must not reference NullByte.Content or Infrastructure.
- Implement the Infrastructure adapter that loads and validates the authored content set and maps its network definitions into the Core-owned representation.
- Create initial Domain network state from the authored server and connection definitions. Generate runtime server IDs when a new game is created; retain the selected content identity with the session. Reset reuses the loaded content.
- Persist contentId and contentVersion in GameSaveSnapshot and the Infrastructure save payload. Do not persist the content formatVersion as a compatibility substitute.
- Require an exact content ID and version match before restoring a save. Reject mismatches before changing the active Domain state or game clock.
- Upgrade the save payload to v2. Migrate v1 saves with an explicit unknown identity sentinel because v1 did not record content identity; do not guess which content set they used. Such saves deserialize but fail the session's strict compatibility check.

**Acceptance criteria**
- A session's initial network is built from authored content through the Core-owned provider contract.
- Core and Domain remain independent of NullByte.Content and Infrastructure.
- Captured and serialized saves retain content identity.
- A matching save restores successfully; an ID or version mismatch leaves the active session and clock unchanged.
- A v1 save is migrated without inventing content identity and is rejected as incompatible by a content-bound session.
- Tests cover authored network mapping, save round-tripping, v1 migration and compatibility failure atomicity.

#### 5.5.4 Processed simulation-time scheduling

- Keep GameClock as the source of speed-scaled elapsed game time and fixed-step accumulation.
- Advance the game-time scheduler only as fixed simulation steps are successfully processed.
- Ensure a scheduled action cannot complete ahead of the simulated world when the loop has accumulated a backlog.
- Cover pause, zero speed, speed changes, backlog, simultaneous deadlines and cancellation.

**Acceptance criteria**
- Scheduler time represents successfully processed simulation time, not raw elapsed clock time.
- Failed simulation steps do not advance scheduler time.
- Scheduled operations complete only after the corresponding simulation time has been processed.

#### 5.5.5 Documentation and verification

- Update ARCHITECTURE.md, DECISIONS.md, IMPLEMENTATION_PLAN.md and ROADMAP.md to reflect implemented boundaries and compatibility behavior.
- Keep M5.5 changes on the existing feature branch/PR and validate with full formatting, build and test CI.
- Do not merge to master without explicit approval.

**M5.5 completion criteria**
1. WPF shutdown awaits asynchronous session disposal safely.
2. The public application surface does not expose generic mutable-state execution.
3. New sessions are built from validated authored network content through Core-owned runtime definitions.
4. Save metadata records content identity, and incompatible saves cannot mutate an active session.
5. The scheduler advances with successfully processed fixed simulation steps.
6. Documentation matches the implemented design and CI is green.

**Explicitly out of scope:** gameplay mechanics, progression runtime mapping, a generic command/event bus, full scripting runtime, and content-editor integration.

### M6 — First playable WPF slice

Build one small, complete loop rather than porting many systems at once. Introduce the first concrete, intention-specific Core use cases alongside their required Domain behavior; return immutable results suitable for Presentation.

1. Start a new game.
2. View player status and the current server.
3. Inspect a small network.
4. Perform a basic hacking action.
5. Receive a reward and observe the economy change.
6. Save, close and reload.

Design the WPF interaction model for the new application; do not mechanically turn every old console command into a button.

**Outcome:** a genuinely playable WPF game with a tested end-to-end loop.

### M7 — Gameplay capability migration

Reconsider and implement capabilities in coherent slices. A preliminary order is:

1. Network and hacking.
2. Economy and upgrades.
3. Programs and tools.
4. Activities (jobs, university, gym and crimes).
5. Narrative and progression (using the authored fact/condition/content model described in Section 4.3).
6. Cloud servers.
7. Factions, augmentations and prestige.

The sequence may change as playtesting identifies what is needed for a coherent game. Reimplement behaviour selectively; do not port old Core structures by default.

### M8 — Content authoring pipeline and editor

- Extend the `NullByte.Content` definitions and validation rules as gameplay/content requirements become clearer.
- Move preserved authored data into the new format as appropriate.
- Rebuild the dedicated content editor against `NullByte.Content`.
- Keep content authoring separate from live game-state editing.
- Add round-trip, validation and compatibility tests, including explicit content-format migration tests.

**Outcome:** content can be authored and validated through reusable content types without depending on the game runtime.

### M9 — Scripting runtime

- Introduce a separate `NullByte.Scripting` project.
- Reference `NullByte.ScriptApi`, not Domain or WPF.
- Implement compilation, execution, diagnostics and lifecycle.
- Design runtime restrictions, reference allow-listing, resource limits and failure containment explicitly.
- Test that scripts cannot access types outside the intended surface through the supported compilation/runtime path.

**Outcome:** scripts operate through a deliberately narrow API boundary.

### M10 — External integrations

- Reconnect the VS Code extension to the new game.
- Define a new editor/game protocol around application-level operations.
- Reintroduce virtual filesystem, diagnostics, completions and script execution workflows as appropriate.
- Preserve useful user workflows without requiring compatibility with the old runtime protocol.

**Outcome:** external tooling works against the new architecture.

### M11 — First new-version release

- Complete and balance the core gameplay loop.
- Validate save compatibility and recovery behaviour for the new format.
- Test installation, startup, upgrades and release packaging.
- Capture the release on a `VersionX_Y` branch.

**Outcome:** a coherent new release rather than a collection of migrated systems.

## 6. Engineering principles

1. **Vertical slices over bulk migration.** Each milestone should deliver something testable.
2. **Domain independent of presentation.** Game rules must be testable without WPF.
3. **No legacy runtime references.** The old implementation is a reference, not a dependency.
4. **Explicit state ownership.** Avoid competing copies of mutable game state.
5. **Deterministic simulation tests.** Control time and randomness.
6. **Persistence is a separate model.** Do not make live runtime objects the permanent save format.
7. **Separate content from runtime state.** Authored definitions, validation and loading contracts belong in Content; live game state and rules belong in Domain.
8. **Narrow script surface.** Scripts see ScriptApi contracts, not internal application or domain objects.
9. **Security is designed, not assumed.** Assembly separation helps define the boundary but does not itself provide sandboxing.
10. **Avoid premature abstraction.** Add projects and interfaces to enforce meaningful boundaries, not simply to follow a template.
11. **Review each migration.** Existing behaviour is a reference; the new design is not obligated to preserve old implementation choices.

## 7. Working agreement

- Agree on the approach and acceptance criteria before each substantial implementation step.
- Prefer feature branches for discrete changes.
- Do not merge to `master` without explicit approval.
- Keep `Version0_8` as the historical release baseline.
- Update this plan when implementation provides evidence for changing the architecture or milestone order.