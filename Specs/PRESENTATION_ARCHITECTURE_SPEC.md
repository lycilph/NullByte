# Presentation Architecture Specification

**Status:** Proposed  
**Baseline:** `feature/hardware-enhanced-interface`  
**Scope:** Refactor the WPF presentation layer so Classic and Enhanced are interchangeable presentation implementations with deliberately shared infrastructure.

## 1. Purpose

NullByte has two interfaces:

- **Classic** — the established terminal-oriented interface.
- **Enhanced** — the hardware-unlocked workspace interface.

They must be interchangeable without replacing, restarting or resetting the game. They should share underlying application/presentation services and a deliberately selected set of ViewModels, but should otherwise be free to develop different interaction models and visual structures.

This specification defines the target architecture and an incremental migration path. It does not prescribe a visual redesign or change gameplay behavior.

## 2. Goals

1. Keep one application process, one WPF host window and one active game session.
2. Make Classic and Enhanced independent presentation implementations.
3. Separate the implementations physically into distinct folders.
4. Share services and only those ViewModels whose responsibilities and interaction contracts are genuinely common.
5. Keep interface switching independent of game lifecycle, save/load and progression.
6. Keep Core independent of WPF and presentation concepts.
7. Make ownership and disposal of shared versus interface-specific resources explicit.
8. Preserve existing behavior while the architecture is migrated.

## 3. Non-goals

- Creating separate executable applications or WPF windows for the two interfaces.
- Splitting the interfaces into separate projects at this stage.
- Forcing common page layouts, navigation models, visual controls or ViewModels.
- Introducing a generic page framework, universal view-model factory or abstraction without a concrete need.
- Changing game rules, unlock behavior, save formats or terminal command behavior.
- Rewriting the existing interfaces as part of the structural move.

## 4. Architectural principles

### 4.1 Interfaces are independent presentation compositions

Each interface owns its shell, navigation, pages, page-level ViewModels, interface-specific controls, styles, resources and animations.

Classic must not depend on Enhanced, and Enhanced must not depend on Classic. Neither interface may instantiate or own the game session or application-wide services.

An interface may consume shared services and selected shared ViewModels through constructor injection or an equivalent explicit composition mechanism.

### 4.2 Share services and selected ViewModels, not screens by default

Sharing is intentional and selective:

- Share application and presentation services when they represent the same underlying capability.
- Share a ViewModel only when its responsibility, state ownership and interaction contract are genuinely the same in both interfaces.
- Do not share a ViewModel merely because two screens display some of the same game data.
- If the interfaces present the same information through different workflows or interaction models, each interface owns its own ViewModel and projects the shared game/session data independently.
- Do not make shared ViewModels depend on interface-specific views, navigation, styles or controls.

The shared terminal is an explicit example of appropriate reuse: both interfaces host the same terminal interaction surface and state, so input, history, completion and notifications survive switching.

### 4.3 One game session

The game session and its lifetime belong to application composition. Switching interfaces must not recreate or replace the session, terminal service, save service or other shared application services.

Both interfaces observe the same active session and submit commands/queries through the existing Core contracts. Long-lived consumers must continue to subscribe through `IGameSession` so they follow runtime replacement after load.

### 4.4 Core remains presentation-agnostic

No interface, shared presentation component or WPF type may be referenced by `NullByte.Core`. Presentation code reads immutable views/queries and submits typed commands; it never accesses mutable game state.

## 5. Target folder structure

Keep the existing `NullByte.Presentation` project. Organize it by responsibility:

```text
NullByte.Presentation/
├── Application/
│   ├── Composition/
│   │   └── ApplicationComposition.cs
│   └── Interface/
│       ├── InterfaceMode.cs
│       ├── IInterfaceSelection.cs
│       └── InterfaceSelectionService.cs
│
├── Interfaces/
│   ├── Classic/
│   │   ├── Views/
│   │   ├── ViewModels/
│   │   ├── Controls/
│   │   └── Resources/
│   └── Enhanced/
│       ├── Views/
│       ├── ViewModels/
│       ├── Controls/
│       └── Resources/
│
├── Shared/
│   ├── Services/
│   ├── ViewModels/
│   ├── Controls/
│   ├── Behaviors/
│   ├── Converters/
│   ├── Infrastructure/
│   └── Resources/
│
├── Terminal/
│   ├── Commands/
│   ├── Completion/
│   ├── Parsing/
│   └── ...
│
├── Startup/
├── Persistence/
├── Settings/
├── Content/
├── Integrations/
├── Views/
│   └── ShellWindow.xaml
├── ViewModels/
│   └── ShellWindowViewModel.cs
├── Resources/
└── App.xaml
```

This is a target organization, not a requirement to create empty folders or move every existing file immediately.

Folder ownership:

- `Application`: application composition and interface selection policy.
- `Interfaces/Classic`: Classic-only shell, pages, page ViewModels, controls and resources.
- `Interfaces/Enhanced`: Enhanced-only shell, pages, page ViewModels, controls and resources.
- `Shared`: explicitly shared presentation services, selected ViewModels, controls and WPF-independent presentation infrastructure.
- `Terminal`: terminal parsing, dispatch, completion and other terminal application logic. It remains outside either interface.
- `Startup`: startup sequence and startup-specific presentation behavior shared by the host.
- `Persistence`, `Settings`, `Content`, `Integrations`: application adapters/services, not owned by either interface.
- `Views/ShellWindow.xaml` and `ViewModels/ShellWindowViewModel.cs`: the single host window and its small interface-selection/hosting responsibility.

The current `Blue` naming should become `Classic` where it describes the interface implementation rather than a color/theme. Theme resource names may continue to describe their actual visual theme.

## 6. Responsibility and ownership

| Responsibility | Owner | Shared? |
|---|---|---|
| WPF application and host window | Application | Yes |
| GameSession and runtime lifecycle | Application composition | Yes |
| Interface preference and unlock-aware selection | Application | Yes |
| Save/load service | Application infrastructure | Yes |
| Settings service | Application infrastructure | Yes |
| Terminal parser, dispatcher and command catalogue | Terminal | Yes |
| Terminal ViewModel and TerminalSurface | Shared presentation | Yes |
| Focused activity terminal interaction | Shared presentation | Yes |
| Common dispatcher abstraction | Shared infrastructure | Yes |
| Classic shell, navigation and pages | Classic | No |
| Classic page-level ViewModels | Classic | No |
| Enhanced shell, navigation and pages | Enhanced | No |
| Enhanced page-level ViewModels | Enhanced | No |
| Interface-specific styling, controls and animation | Respective interface | No |

This table identifies current intended ownership, not a mandate to move a class solely because its name appears here. During migration, preserve behavior and move classes according to their actual responsibilities.

### Shared ViewModel admission criteria

A ViewModel belongs in `Shared/ViewModels` only when all of the following are true:

1. Both interfaces need the same state and commands, not merely similar displayed data.
2. Its behavior does not depend on a particular interface's navigation or visual structure.
3. It can be consumed without references to either interface folder.
4. A single lifetime and state instance across interface switching is desirable.

Otherwise, keep separate ViewModels in the respective interface folders. Common data access should be shared through services, session contracts or small reusable application-facing operations rather than forcing a shared screen model.

## 7. Interface hosting and switching

### 7.1 Host responsibilities

The host window is responsible for:

- Displaying the startup overlay and the active interface.
- Binding to the active interface's root ViewModel.
- Responding to interface-selection changes.
- Keeping host-level behavior (window lifetime, global shortcuts and shutdown) outside the interface implementations.

The host must not know about individual pages, tabs, stats panels, journal workflows or interface-specific controls.

### 7.2 Interface composition

Each interface should have a clear composition boundary that receives the dependencies it needs and exposes its root ViewModel (or equivalent root presentation object) to the host.

A small interface abstraction/factory may be introduced if it simplifies lifecycle and selection. It should not become a generic UI framework. Avoid passing a large service locator or the entire application container into an interface.

The host should select between two independently composed roots. WPF view resolution can use explicit data templates or another simple mapping local to the presentation project.

### 7.3 Switching lifecycle

When switching interfaces:

1. Validate that the requested interface is currently available (including the Enhanced hardware unlock).
2. Persist an explicit user preference through the existing settings mechanism.
3. Activate the selected interface root.
4. Dispose the outgoing interface's interface-specific subscriptions/resources when it is no longer needed.
5. Preserve shared services and shared ViewModels according to their application/session lifetime.

Whether interface roots are retained while inactive or recreated on each switch is an implementation choice. Choose the simplest lifecycle that preserves expected state and avoids duplicate subscriptions. The game session and shared terminal state must survive either approach.

Buying the Enhanced unlock makes Enhanced available but must not force a switch. A stored Enhanced preference that is no longer valid must safely fall back to Classic, consistent with current behavior.

### 7.4 Shared state across switches

The terminal's output, input draft, history, completion state and notification subscriptions must not be lost merely because the active interface changes. The shared terminal ViewModel and terminal service therefore must not be owned or disposed by either interface.

Other shared ViewModels should likewise have an explicit owner and lifetime. Interface-specific ViewModels are disposed with their interface composition.

## 8. Dependency rules

The following dependency rules are normative:

1. `Shared` must not reference `Interfaces/Classic` or `Interfaces/Enhanced`.
2. `Interfaces/Classic` and `Interfaces/Enhanced` may depend on `Shared` and application-facing contracts.
3. Neither interface may reference the other.
4. Neither interface may create, replace or dispose the game session or application-wide services.
5. Application composition may reference both interfaces and is the only place that coordinates their construction.
6. `Terminal` must not depend on either interface.
7. Core must not reference Presentation or WPF.
8. Shared services and ViewModels must not reference interface-specific resource dictionaries, controls or navigation types.

Use project/folder-level tests or focused architecture tests where practical to protect these boundaries. Do not introduce a separate architecture-test framework solely for this purpose.

## 9. Resource and theme boundaries

- Classic and Enhanced own their own theme dictionaries, styles, templates and interface-specific visual resources.
- Shared controls must declare their resource needs deliberately and must not accidentally rely on whichever interface theme was loaded first.
- Shared resources belong in `Shared/Resources`; application-wide resources that are genuinely global may remain under `Resources`.
- Use `DynamicResource` for values that must respond to theme changes.
- Keep the existing single WPF resource assembly/project arrangement; do not introduce a separate resources project.
- Do not merge both complete interface themes globally if that creates key collisions or hidden coupling. Load interface-specific dictionaries at the appropriate interface root.

## 10. Migration plan

Migrate incrementally from `feature/hardware-enhanced-interface`:

### Step 1 — Establish folder ownership

- Create the target folders that are needed.
- Move Classic-specific views, ViewModels, controls and resources into `Interfaces/Classic`.
- Move Enhanced-specific views, ViewModels, controls and resources into `Interfaces/Enhanced`.
- Move only clearly shared presentation components into `Shared`.
- Keep the terminal application logic in `Terminal`.
- Update namespaces, XAML paths, resource references and tests.
- Do not intentionally change runtime behavior.

### Step 2 — Clarify shared ownership

- Identify shared services and selected shared ViewModels.
- Make their dependencies explicit.
- Ensure shared objects are created and disposed by application composition, not by an interface.
- Verify terminal state and subscriptions survive interface switching and session replacement.

### Step 3 — Thin the host and formalize interface composition

- Reduce the host ViewModel to active-root selection and host-level responsibilities.
- Introduce the smallest useful interface factory/composition contract.
- Move interface-specific composition out of the host.
- Keep unlock validation, preference persistence and fallback in the application interface-selection service.
- Avoid broad generic abstractions.

### Step 4 — Verify and document boundaries

- Add or update tests for interface availability, preference persistence, fallback and switching.
- Verify shared terminal state survives switching.
- Verify interface-specific subscriptions are disposed and are not duplicated after repeated switching.
- Verify both interfaces observe the same game session and follow session replacement.
- Verify dependency rules and update `Docs/WPF.md` and `Docs/ARCHITECTURE.md`.

Each step should leave the application buildable and testable. Visual inspection remains a user-led activity; do not launch the WPF application for visual review without explicit approval.

## 11. Acceptance criteria

The architecture is accepted when:

- [ ] Classic and Enhanced have separate folders for their views, ViewModels, controls and resources.
- [ ] The application still has one WPF host window and one active game session.
- [ ] Both interfaces can be selected without restarting or resetting the game.
- [ ] The host does not contain page-specific or interface-specific presentation logic.
- [ ] Each interface owns its own shell/navigation/page ViewModels and visual resources.
- [ ] Shared services have explicit application/shared ownership and are not disposed by an interface.
- [ ] Only deliberately selected ViewModels are shared; overlapping display data alone does not justify sharing.
- [ ] The shared terminal's output, input draft, history and completion behavior survive interface switching.
- [ ] Interface-specific subscriptions/resources are disposed or retained according to one explicit, tested lifecycle, without duplicate subscriptions.
- [ ] Enhanced availability and preference fallback continue to respect the hardware unlock.
- [ ] Loading/replacing a game runtime does not leave either interface or shared consumers attached to a stale runtime.
- [ ] Core remains free of WPF and Presentation dependencies.
- [ ] Existing gameplay and interface-selection tests remain green, with new tests covering the architecture and lifecycle behavior.

## 12. Current implementation context

The baseline already has a single `ShellWindow`, a shared terminal surface, a `GameSession`, `InterfaceSelectionService`, settings and save services, plus Enhanced-specific journal, stats and settings ViewModels. Preserve these working foundations.

The main architectural change is to make ownership explicit and remove the host ViewModel as the place where both interface compositions are assembled. Do not duplicate the terminal or application services in order to achieve folder separation.

The existing `Docs/WPF.md` describes current behavior and should be updated as implementation lands. This specification describes the intended architecture; it should remain active until the acceptance criteria are met.
