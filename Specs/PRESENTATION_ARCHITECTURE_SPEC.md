# Presentation Architecture Specification

> **Historical:** Retained for design history only. This file is not an active specification; current behavior is documented in `Docs/`.

**Status:** Historical — implemented
**Baseline:** current `master`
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
9. Keep interface-specific entry points and lifecycle hooks (such as the Enhanced editor and terminal operation panel) out of the host and shared components.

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

The shared terminal is an explicit example of appropriate reuse: both interfaces host the same terminal interaction surface and state, so input, history, completion and notifications survive switching. The same applies to shared activity presentation (`ActivityPresenter`) and shell-level presentation such as the debug drawer.

Enhanced-only workflows such as the built-in editor, System page, Botnet, Cloud servers, Journal, Stats, Settings and the timed terminal operation panel remain Enhanced-owned even where they display game data that Classic also displays. They do not become shared merely because they consume the same Core views or queries.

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
│   ├── Interface/
│   │   ├── InterfaceKind.cs
│   │   ├── IInterfaceSelection.cs
│   │   └── InterfaceSelectionService.cs
│   ├── ShellWindow.xaml
│   ├── ShellWindow.xaml.cs
│   └── MainWindowViewModel.cs
│
├── Interfaces/
│   ├── Classic/
│   │   ├── ClassicInterfaceComposition.cs
│   │   ├── Views/            Classic shell view
│   │   ├── ViewModels/       status bar and operations strip
│   │   ├── Controls/
│   │   └── Resources/        ClassicTheme.xaml
│   └── Enhanced/
│       ├── EnhancedInterfaceComposition.cs
│       ├── Views/            shell, pages and Editor views
│       ├── ViewModels/       shell, pages, journal, stats, settings, botnet,
│       │                     cloud, System and terminal-operation ViewModels
│       ├── Editor/           editor services, document/explorer/shortcuts VMs
│       ├── Controls/         NavigationTabButton, TerminalOperationPanel
│       └── Resources/        EnhancedTheme.xaml, EnhancedStyles.xaml,
│                             SystemCommunication.jpg
│
├── Shared/
│   ├── Activities/           ActivityPresenter, ActivityDisplay, ActivityBlockingBinding
│   ├── Controls/             TerminalSurface, IFocusableShell
│   ├── Dialogs/              dialog service, message/new-game dialog VMs/views
│   ├── Infrastructure/       IDispatcher, UIDispatcher, ViewProjection
│   ├── Resources/            DialogStyles.xaml, DialogTemplates.xaml
│   └── ViewModels/           TerminalViewModel, DebugViewModel, ...
│
├── Terminal/
│   ├── Commands/
│   ├── Completion/
│   └── ...                   parser, dispatcher, catalog, history, formatting, ScriptRunner
├── Startup/                  overlay, boot sequence, title animation, startup VM
├── Persistence/
├── Settings/
├── Content/
├── nullbyte.ico              application icon
├── App.xaml
└── App.xaml.cs
```

This is a target organization, not a requirement to create empty folders or move every existing file immediately.

Folder ownership:

- `Application`: application composition, interface selection policy and the host shell window. `ApplicationComposition` constructs and disposes the shared session, runtime, services, terminal, dialogs and shared presentation state; interface selection policy lives in `Application/Interface`; `ShellWindow` and `MainWindowViewModel` host interface roots, the startup overlay, host-level chrome/debug/global shortcuts and shutdown coordination.
- `Interfaces/Classic`: Classic-only shell, composition root, status bar/operations ViewModels, controls and resources.
- `Interfaces/Enhanced`: Enhanced-only shell, composition root, navigation, pages, Editor, terminal-operation ViewModel, controls and resources.
- `Shared`: explicitly shared presentation ViewModels (`TerminalViewModel`, `ActivityPresenter`, `DebugViewModel`, ...), shared controls (`TerminalSurface`), dialogs, WPF-independent presentation infrastructure and shared resources.
- `Terminal`: terminal parsing, dispatch, completion, catalog, history, formatting, script notification bridge and other terminal application logic. It remains WPF-free and outside either interface.
- `Startup`: startup sequence, title animation, boot overlay and startup-specific presentation behavior shared by the host.
- `Persistence`, `Settings`, `Content`: application adapters/services, not owned by either interface.
- Project root: `App.xaml`/`App.xaml.cs`, the application icon and the single WPF project file.

The earlier `Blue` to `Classic` naming migration is complete on current `master` (`ClassicShellView`, `ClassicTheme.xaml`, `InterfaceKind.Classic`). Keep `Classic` for the interface implementation; theme resource names may continue to describe their actual visual theme.

## 6. Responsibility and ownership

| Responsibility | Owner | Shared? |
|---|---|---|
| WPF application, composition root and host window | Application | Yes |
| GameSession, GameRuntime and ScriptRuntime lifecycle | Application composition | Yes |
| Save/load, autosave, new-game, settings and content services | Application infrastructure | Yes |
| Interface preference and unlock-aware selection | Application/Interface | Yes |
| Startup overlay, title animation and boot sequence | Startup (host) | Yes |
| Dialog service and message/new-game dialogs | Shared presentation | Yes |
| Common dispatcher abstraction and view projection | Shared infrastructure | Yes |
| Terminal parser, dispatcher, catalogue, completion and history | Terminal | Yes |
| Terminal ViewModel and TerminalSurface | Shared presentation | Yes |
| Shared activity presenter/display and focused-activity interaction | Shared presentation | Yes |
| Shell-level debug drawer | Shared presentation | Yes |
| Classic shell, status bar and operations strip | Classic | No |
| Classic controls, theme and visual resources | Classic | No |
| Enhanced shell, navigation, workspace/journal, stats and settings | Enhanced | No |
| Enhanced Botnet, Cloud servers, System and Editor | Enhanced | No |
| Enhanced terminal-operation ViewModel and panel | Enhanced | No |
| Enhanced controls, theme, styles and visual resources | Enhanced | No |

This table identifies current intended ownership, not a mandate to move a class solely because its name appears here. During migration, preserve behavior and move classes according to their actual responsibilities.

### Shared ViewModel admission criteria

A ViewModel belongs in `Shared/ViewModels` only when all of the following are true:

1. Both interfaces need the same state and commands, not merely similar displayed data.
2. Its behavior does not depend on a particular interface's navigation or visual structure.
3. It can be consumed without references to either interface folder.
4. A single lifetime and state instance across interface switching is desirable.

Otherwise, keep separate ViewModels in the respective interface folders. Common data access should be shared through services, session contracts or small reusable application-facing operations rather than forcing a shared screen model.

`TerminalOperationViewModel` is an example of a deliberately non-shared presenter: only Enhanced displays the timed-operation panel, so the ViewModel stays in `Interfaces/Enhanced` even though the shared `TerminalSurface` control provides the visual slot for it.

## 7. Interface hosting and switching

### 7.1 Host responsibilities

The host window is responsible for:

- Displaying the startup overlay and the active interface.
- Binding to the active interface's root ViewModel.
- Responding to interface-selection changes and applying the active interface's theme and taskbar icon.
- Keeping host-level behavior (window lifetime, chrome, global shortcuts such as the debug drawer and shutdown coordination) outside the interface implementations.

The host must not know about individual pages, tabs, stats panels, journal workflows, editor documents, terminal operation panels or interface-specific controls. It must not reach into a specific interface's page ViewModels for editor open, warm-up or close-confirmation hooks; those belong to the interface composition.

### 7.2 Interface composition

Each interface should have a clear composition boundary that receives the dependencies it needs and exposes its root ViewModel (or equivalent root presentation object) to the host. The Classic composition owns the classic status bar and operations strip ViewModels. The Enhanced composition owns the Enhanced shell, pages, Editor, terminal-operation presenter and their lifetimes.

A minimal interface root/contract may expose host-needed hooks such as disposal, initial async warm-up and shutdown confirmation without exposing interface pages or editor types. A small interface abstraction/factory may be introduced if it simplifies lifecycle and selection. It should not become a generic UI framework. Avoid passing a large service locator or the entire application container into an interface.

The host should select between two independently composed roots. WPF view resolution can use explicit data templates or another simple mapping local to the presentation project.

### 7.3 Switching lifecycle

When switching interfaces:

1. Validate that the requested interface is currently available (including the Enhanced hardware unlock).
2. Persist an explicit user preference through the existing settings mechanism.
3. Activate the selected interface root.
4. Dispose the outgoing interface's interface-specific subscriptions/resources when it is no longer needed.
5. Preserve shared services and shared ViewModels according to their application/session lifetime.

Whether interface roots are retained while inactive or recreated on each switch is an implementation choice. Current `master` retains both composed roots and toggles visibility and theme; retaining them is acceptable and keeps interface state such as editor documents intact. If roots are recreated, preserve expected interface state and avoid duplicate subscriptions. The game session and shared terminal state must survive either approach.

Buying the Enhanced unlock makes Enhanced available but must not force a switch. A stored Enhanced preference that is no longer valid must safely fall back to Classic, consistent with current behavior.

### 7.4 Shared state across switches

The terminal's output, input draft, history, completion state and notification subscriptions must not be lost merely because the active interface changes. The shared terminal ViewModel and terminal service therefore must not be owned or disposed by either interface. The shared `ActivityPresenter`, `DebugViewModel`/debug drawer state and shared services likewise live outside the interfaces.

Other shared ViewModels should likewise have an explicit owner and lifetime. Interface-specific ViewModels are disposed with their interface composition; Enhanced-only page activity (Botnet/System subscriptions, editor blocking) must still deactivate correctly while inactive or blocked.

## 8. Dependency rules

The following dependency rules are normative:

1. `Shared` must not reference `Interfaces/Classic` or `Interfaces/Enhanced`.
2. `Interfaces/Classic` and `Interfaces/Enhanced` may depend on `Shared` and application-facing contracts.
3. Neither interface may reference the other.
4. Neither interface may create, replace or dispose the game session or application-wide services.
5. Application composition may reference both interfaces and is the only place that coordinates their construction.
6. `Terminal` must not depend on either interface. It may depend on application-facing contracts such as interface selection, save/new-game services and WPF-free presentation types.
7. Core must not reference Presentation or WPF.
8. Shared services and ViewModels must not reference interface-specific resource dictionaries, controls or navigation types.
9. The host shell window and host ViewModel may reference only application/shared contracts and interface roots, never individual page ViewModels, Editor types or other interface-specific presentation logic.
10. Interface-specific presenters rendered through shared controls must cross the boundary through an explicit shared contract or an interface-owned wrapper. For example, the Enhanced timed-operation panel must not require `Shared/Controls/TerminalSurface` to reference an Enhanced ViewModel type; either the panel lives in an Enhanced wrapper/overlay around `TerminalSurface` or `TerminalSurface` consumes a small shared presentation contract.

Use project/folder-level tests or focused architecture tests where practical to protect these boundaries. Do not introduce a separate architecture-test framework solely for this purpose.

## 9. Resource and theme boundaries

- Classic and Enhanced own their theme dictionaries, styles, templates, controls and interface-specific assets under their interface folders.
- Shared resources belong in `Shared/Resources`; application-wide resources/assets that are genuinely global (for example the application icon) may remain at the project root.
- Shared controls must declare their resource needs deliberately and must not accidentally rely on whichever interface theme was loaded first. Shared host-level controls such as `TerminalSurface`, `DebugPanel` and dialogs consume theme keys through `DynamicResource`, and each interface theme must satisfy those shared keys.
- Use `DynamicResource` for values that must respond to theme changes.
- Apply the active interface's theme dictionary at the host/interface boundary (`ShellWindow` already swaps the active dictionary and taskbar icon). Avoid merging the complete interface theme and styles into every view, which obscures ownership and risks key collisions.
- Keep the existing single WPF resource assembly/project arrangement; do not introduce a separate resources project.
- Do not merge both complete interface themes globally if that creates key collisions or hidden coupling. Load interface-specific dictionaries at the appropriate interface root; shared dialog dictionaries may be merged at application level.
- Move interface-specific icons/images with their interface (for example `nullbyte.classic.ico`, `nullbyte.enhanced.ico` and Enhanced's `SystemCommunication.jpg`); keep only shared application assets in root `Resources`.
- Update resource URI/style tests (`ShellWindowChromeTests`, Enhanced style view tests) alongside resource moves.

## 10. Migration plan

Migrate incrementally from current `master`:

### Step 1 — Establish folder ownership

- Create target folders as files move; do not create empty framework folders.
- Move Classic-only presentation into `Interfaces/Classic`: `ClassicShellView`, Classic theme/resources, and the status bar/operations strip ViewModels (`StatusBarViewModel`, `OperationsViewModel`).
- Move Enhanced-only presentation into `Interfaces/Enhanced`: `EnhancedShellViewModel`, workspace/journal/stats/settings ViewModels and views, `BotnetViewModel`, `CloudServersViewModel`/`CloudServerItemViewModel`, `SystemChannelViewModel`, `TerminalOperationViewModel`, `EnhancedSkillViewModel`, `NavigationTabButton`, `DialogueSelectionConverter`, Editor ViewModels/services/views/shortcuts dialog, Enhanced theme/styles and assets.
- Move shared presentation into `Shared`: `TerminalSurface`, `TerminalViewModel`, `ActivityPresenter`/`ActivityDisplay`, `DebugViewModel`/`DebugPanel`, dialog service/contracts/views, `ViewProjection` and dispatchers.
- Move `StartupViewModel` alongside the existing startup overlay/boot components in `Startup/`.
- Move interface selection types to `Application/Interface` (`InterfaceKind`, `IInterfaceSelection`, `InterfaceSelectionService`). Keep `Terminal`, `Persistence`, `Settings` and `Content` in their application-facing folders.
- Update namespaces, XAML paths, resource URIs, csproj resource links and tests. The `Blue` to `Classic` naming migration is already complete; do not intentionally change runtime behavior.

### Step 2 — Clarify shared ownership and seams

- Identify shared services and selected shared ViewModels and make their dependencies explicit.
- Ensure shared objects are created and disposed by application composition (or the shared host owner), not by an interface.
- Resolve shared-control/interface-specific seams without moving Enhanced-only presenters into Shared: keep `TerminalOperationViewModel` in Enhanced and either host the operation panel in an Enhanced wrapper/overlay or pass a small shared presentation contract to `TerminalSurface`.
- Verify terminal state and subscriptions survive interface switching and session replacement, and that long-lived shared consumers follow session replacement.

### Step 3 — Thin the host and formalize interface composition

- Reduce the host ViewModel (`MainWindowViewModel`) to host-level startup/shell responsibilities and active-root selection.
- Move Classic status/operations ownership into the Classic composition and Enhanced shell/pages/Editor/terminal-operation construction into the Enhanced composition.
- Introduce the smallest useful interface root/contract needed for root binding, disposal, warm-up and shutdown confirmation.
- Remove host-level reach-throughs such as `MainWindowViewModel.Enhanced`, `OpenInEditorAsync` and `ConfirmEditorCloseAsync`. Wire the terminal `edit` callback, language-service warm-up, Editor close confirmation and other interface-specific hooks through interface composition or small shared contracts instead of having `App` or the host reference Editor types.
- Keep unlock validation, preference persistence and fallback in `InterfaceSelectionService`. Avoid broad generic abstractions.

### Step 4 — Verify and document boundaries

- Add or update tests for interface availability, preference persistence, fallback and switching.
- Verify shared terminal state survives switching; make retained/recreated interface state behavior (including Editor documents) explicit and tested.
- Verify interface-specific subscriptions are disposed or deactivated and are not duplicated after repeated switching (including Enhanced Botnet/System/editor blocking).
- Verify both interfaces and shared consumers observe the same game session and follow session replacement without retaining stale runtimes.
- Add light boundary checks for shared-to-interface and host-to-page/editor references where practical without a separate architecture-test framework.
- Update `Docs/WPF.md` and `Docs/ARCHITECTURE.md` as implementation lands.

Each step should leave the application buildable and testable. Visual inspection remains a user-led activity; do not launch the WPF application for visual review without explicit approval.

## 11. Acceptance criteria

The architecture is accepted when:

- [ ] Classic and Enhanced have separate folders for their views, ViewModels, controls and resources, including Classic status/operations ViewModels and Enhanced page, Editor and terminal-operation ViewModels.
- [ ] The application still has one WPF host window and one active game session.
- [ ] Both interfaces can be selected without restarting or resetting the game.
- [ ] The host does not contain page-specific or interface-specific presentation logic or reach-throughs into Editor/page ViewModels.
- [ ] Each interface owns its own shell/navigation/page/Editor ViewModels and visual resources.
- [ ] Shared services and shared presentation objects have explicit application/shared ownership and are not disposed by an interface.
- [ ] Only deliberately selected ViewModels are shared; overlapping display data alone does not justify sharing, and Enhanced-only presenters such as `TerminalOperationViewModel` remain Enhanced-owned.
- [ ] Shared code and shared controls do not reference interface folders or interface-specific types, including the `TerminalSurface` operation-panel seam.
- [ ] The shared terminal's output, input draft, history and completion behavior survive interface switching.
- [ ] Interface-specific subscriptions/resources are disposed or retained according to one explicit, tested lifecycle, without duplicate subscriptions.
- [ ] Enhanced availability and preference fallback continue to respect the hardware unlock.
- [ ] Loading/replacing a game runtime does not leave either interface or shared consumers attached to a stale runtime.
- [ ] Resource/theme loading respects interface ownership, shared controls render under both interfaces, and resource/style tests are updated for moved resources.
- [ ] Core remains free of WPF and Presentation dependencies.
- [ ] Existing gameplay, terminal, editor, resource and interface-selection tests remain green, with new tests covering the architecture and lifecycle behavior.

## 12. Current implementation context

Current `master` already provides the behavior this refactor must preserve. Its presentation layer is still mostly organized by technical kind rather than interface ownership:

- `App.xaml.cs` is the composition root: it loads settings and content, creates save/autosave/new-game services, `GameSession`, `ScriptRuntime`, `InterfaceSelectionService`, `CommandTerminal`, dialogs, startup reveal, Editor language-service warm-up and shutdown coordination, and constructs `MainWindowViewModel` plus the WPF window.
- `MainWindowViewModel` composes the long-lived shared `StatusBarViewModel`, `OperationsViewModel`, `ActivityPresenter`, `TerminalViewModel` and `DebugViewModel`, and creates `EnhancedShellViewModel` when an `IInterfaceSelection` is attached. `ClassicShellView` binds directly to the host ViewModel; `EnhancedShellView` binds to `EnhancedShellViewModel`. The host also forwards Editor open and close-confirmation calls to `Enhanced`.
- Enhanced already includes Workspace (Terminal/Journal), Botnet, Cloud servers, the full-window System page, Settings, the built-in Editor (ViewModels/services/views/shortcuts dialog and Roslyn language-service warm-up) and the terminal timed-operation panel (`TerminalOperationViewModel` supplied through `TerminalSurface.Operation`). Its views and ViewModels currently sit in root `Views/`, `ViewModels/`, `Editor/` and `Views/Editor/`.
- Shared presentation already includes `TerminalSurface`/`TerminalViewModel`, `ActivityPresenter`/`ActivityDisplay`, `DebugViewModel`/`DebugPanel`, startup overlay/title animation/boot sequence, the dialog service/views, `ViewProjection` and dispatchers. `InterfaceSelectionService` and `IInterfaceSelection` live in `Interface/`; `InterfaceKind` lives in `Settings/`.
- Resources are mixed: `Resources/ClassicTheme.xaml` and `Resources/EnhancedTheme.xaml` share key sets; `ShellWindow` swaps the active theme dictionary and taskbar icon on interface change, `App.xaml` merges `ClassicTheme.xaml` globally, and Enhanced views also merge `EnhancedTheme.xaml` and `EnhancedStyles.xaml` locally. Shared controls (`TerminalSurface`, `DebugPanel`) and dialogs consume theme keys through `DynamicResource`.
- The earlier `Blue` to `Classic` naming migration is already complete (`ClassicShellView`, `ClassicTheme.xaml`, `InterfaceKind.Classic`).

The architectural change is therefore structural: move files into ownership folders, move Classic status/operations and Enhanced shell/page/Editor/operation composition out of the host into interface compositions, resolve the shared-control/Enhanced-presenter seam, and simplify host hooks without duplicating the terminal or application services.

`Docs/WPF.md` describes current behavior and should be updated as implementation lands. This specification describes the intended architecture; it should remain active until the acceptance criteria are met.
