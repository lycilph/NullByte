# WPF Rebuild Plan

**Status:** Preliminary plan — subject to refinement as implementation reveals details.

This document records the agreed direction for rebuilding NullByte around a WPF application. It covers the repository reset, target architecture, and an incremental implementation roadmap.

## 1. Goals and constraints

- Replace the console host with a WPF application; the console is not a future alternative host.
- Treat the existing implementation as a behavioural and design reference, not as a code dependency.
- Keep the new implementation independent of legacy runtime assemblies and namespaces.
- Prefer a deliberately designed architecture over mechanically porting the old project structure.
- Build in small, testable increments, with explicit acceptance criteria for each step.
- Preserve useful design material and authored content even when the old implementation projects are removed.

## 2. Branch strategy

- **`Version0_8`** is the preserved release/reference baseline.
- **`master`** is the development line for the new implementation.
- Future `VersionX_Y` branches represent release snapshots.
- Do not routinely merge the legacy implementation into the new development line. Inspect it when needed and selectively reimplement behaviour.
- Use feature branches for substantial changes. Do not merge to `master` without explicit approval.

At the time this plan was drafted, `Version0_8` and `master` pointed to the same commit. The first cleanup on `master` establishes their separation; `Version0_8` must remain unchanged.

## 3. Repository cleanup

### 3.1 Keep

- **`NullByte/`** — the WPF application. The more developed WPF shell from `feature/wpf-host-first-steps` is the intended starting point; bring its useful views, view models, navigation and application setup into the new development line deliberately rather than merging the branch wholesale.
- **`NullByte.slnx`** — simplify to the WPF application initially, then add new projects as their boundaries are established.
- **`.github/`**, **`.gitignore`**, **`.gitattributes`**, **`global.json`** and **`Scripts/check-formatting.ps1`** — retain and adapt build/CI configuration as needed.
- **`NullByte.vscode/`** — preserve as a separate tool, outside the initial .NET solution. Its integration will be revisited after the new game and protocol boundaries exist.
- Design/reference documents: `NullByte Game Design Document.md`, `NARRATIVE.md`, `AIPromptsTemplate.md`, and useful material in `wiki/`.

### 3.2 Remove from the new development line

Remove the legacy runtime projects and their tests from the solution and working tree:

- `NullByte.ConsoleUI`
- `NullByte.Core`
- `NullByte.Scripting`
- `NullByte.Shell`
- `NullByte.Editor`
- `NullByte.Tools`
- Their corresponding test projects

Also keep the legacy content implementation and editor out of the initial solution:

- `NullByte.Content`
- `NullByte.ContentEditor`
- `NullByte.Content.Tests`
- `NullByte.ContentEditor.Tests`

This does not mean discarding their useful work. Preserve authored JSON content (network, progression, narrative discoveries and narrative events) as data/reference material, separate from the old loaders, serializers and Core dependencies. Preserve the content editor source as a reference for a later redesign against the new content model.

### 3.3 Documentation and build cleanup

Update `README.md`, `ARCHITECTURE.md`, `CODEBASE.md`, `DEVELOPMENT.md`, `DECISIONS.md` and `ROADMAP.md` so they describe the new direction. Historical decisions may be retained when clearly labelled as legacy context.

The initial solution should contain only the WPF application as a .NET project. CI should build that solution and run the tests that exist for the new projects.

### 3.4 Cleanup acceptance criteria

1. `Version0_8` remains unchanged.
2. `master` has the WPF application as its only initial .NET project.
3. No references to removed legacy runtime projects remain in the solution or build configuration.
4. Authored content and useful design/reference material are preserved.
5. The WPF application builds and launches.
6. CI validates the new baseline.
7. Repository documentation accurately describes the new starting point.

## 4. Target architecture

The initial project set is intentionally small:

| Project | Responsibility |
|---|---|
| `NullByte` | WPF executable, presentation, views, view models, navigation and composition root |
| `NullByte.Application` | Use cases, application lifecycle, orchestration and application-facing state |
| `NullByte.Domain` | Game state, entities, rules, domain services and simulation |
| `NullByte.ScriptApi` | Small, stable public contract exposed to scripts; no dependency on Domain, WPF or Infrastructure |
| `NullByte.Infrastructure` | Persistence, filesystem, content loading and external integrations |

Add projects only when their responsibilities and dependency boundaries are clear. A separate content editor and scripting runtime can be introduced later.

### 4.1 Dependency direction

- WPF (`NullByte`) calls application use cases.
- Application depends on Domain and defines ports/contracts for external capabilities.
- Domain has no dependency on WPF, Infrastructure, persistence technology or scripting runtime.
- Infrastructure implements contracts defined by inner layers and is composed at application startup.
- The script runtime, when introduced, references `NullByte.ScriptApi`, not Domain or the WPF application.

The WPF layer should not mutate domain entities directly. It should request actions through application-facing operations and display view-model projections.

### 4.2 Script API assembly — establish upfront

A dedicated `NullByte.ScriptApi` assembly is an early architectural foundation, not a later scripting detail. Establish its project and dependency rules during the initial architecture setup, before implementing the scripting runtime.

Its purpose is to define the narrow, intentional surface that user scripts can see. It should contain only the public contracts and supporting types needed by scripts, for example:

- Script-facing interfaces/facades such as the top-level game API.
- Small DTOs and value types returned to or accepted from scripts.
- Script-facing enums, result types and documented exceptions.
- Attributes or metadata required by the script API, if needed.

It must not expose internal Domain entities, application services, WPF types, Infrastructure types, arbitrary service-provider access or general host objects. Avoid returning mutable internal objects; use explicit operations and stable data-transfer types.

The application layer (or a dedicated adapter within the application boundary) should implement the script-facing contracts and translate calls into application/domain operations. The scripting runtime should compile and execute scripts against the ScriptApi assembly only, in addition to the explicitly approved framework references required by the runtime.

**Security qualification:** a separate assembly creates a narrower compile-time/API boundary and makes reference allow-listing easier, but assembly separation alone is not a security sandbox. Runtime restrictions, host-object exposure, resource limits and containment still require their own design and tests. In-process .NET code should not be treated as safely sandboxed merely because it references a small API assembly.

## 5. Preliminary implementation roadmap

Milestones are outcomes, not fixed estimates. Break each into small implementation steps with tests and acceptance criteria before starting it.

### M0 — Repository reset

- Preserve `Version0_8`.
- Clean `master` as described above.
- Bring across the useful WPF shell work from `feature/wpf-host-first-steps`.
- Establish a clean build and CI baseline.
- Update repository documentation.

**Outcome:** a clean, runnable WPF starting point.

### M1 — WPF application foundation

- Establish the application shell, main window and navigation.
- Set MVVM conventions and view/view-model composition.
- Establish styles, themes and resource dictionaries.
- Define view-model and navigation lifetimes.
- Establish application startup, shutdown and error handling.
- Add dependency injection only to the extent it helps composition remain explicit and testable.

**Outcome:** a functioning WPF shell with no game-runtime dependency.

### M2 — Architectural contracts and ScriptApi boundary

- Create `NullByte.Domain` and `NullByte.Application` with minimal initial structure.
- Create `NullByte.ScriptApi` as a small, dependency-light assembly.
- Document and test project-reference rules.
- Define how application adapters will implement script-facing contracts.
- Do not implement the full scripting runtime yet.

**Outcome:** the core dependency boundaries, including the script-facing assembly boundary, are established before gameplay and scripting implementation expand.

### M3 — Domain foundation

- Introduce the minimum game concepts: player, game state, server, network, money and basic resources.
- Define ownership and invariants for mutable state.
- Introduce controllable time and randomness so simulation tests are deterministic.
- Keep game rules independent of WPF and persistence.

**Outcome:** a small domain model that can be tested independently.

### M4 — Application layer and lifecycle

- Implement new-game creation, reset, pause/resume and simulation advancement.
- Define application use cases for player actions.
- Ensure UI interactions cross the application boundary rather than directly modifying domain state.
- Define the lifecycle and threading model explicitly before adding asynchronous UI/game interactions.

**Outcome:** the game can be created and controlled without the UI depending on internal domain objects.

### M5 — Persistence and infrastructure

- Add `NullByte.Infrastructure`.
- Define a versioned save format independent of live runtime object graphs.
- Implement save, load, migrations and storage.
- Add tests for round-trip behaviour and invalid/old save data.
- Introduce content loading only when the new content format is sufficiently defined.

**Outcome:** a game can be saved, closed and restored reliably.

### M6 — First playable WPF slice

Build one small, complete loop rather than porting many systems at once:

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
5. Narrative and progression.
6. Cloud servers.
7. Factions, augmentations and prestige.

The sequence may change as playtesting identifies what is needed for a coherent game. Reimplement behaviour selectively; do not port old Core structures by default.

### M8 — Content pipeline and editor

- Establish the new content schema and validation rules.
- Move preserved authored data into the new format as appropriate.
- Rebuild the dedicated content editor against the new content model.
- Keep content authoring separate from live game-state editing.
- Add round-trip, validation and compatibility tests.

**Outcome:** content can be authored and validated without depending on the old Core assembly.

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
7. **Narrow script surface.** Scripts see ScriptApi contracts, not internal application or domain objects.
8. **Security is designed, not assumed.** Assembly separation helps define the boundary but does not itself provide sandboxing.
9. **Avoid premature abstraction.** Add projects and interfaces to enforce meaningful boundaries, not simply to follow a template.
10. **Review each migration.** Existing behaviour is a reference; the new design is not obligated to preserve old implementation choices.

## 7. Working agreement

- Agree on the approach and acceptance criteria before each substantial implementation step.
- Prefer feature branches for discrete changes.
- Do not merge to `master` without explicit approval.
- Keep `Version0_8` as the historical release baseline.
- Update this plan when implementation provides evidence for changing the architecture or milestone order.
