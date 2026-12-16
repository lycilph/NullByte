# WPF Presentation Conventions

This document describes how the WPF application organizes its XAML, views, view models and shared resources. These conventions apply to the `NullByte.Presentation` project; they do not define responsibilities for `NullByte.Core`, Domain or other application layers.

## Folder and namespace organization

Keep views and view models in separate top-level folders. Organize both by feature, and keep their namespace structures aligned:

```text
NullByte.Presentation/
├── Views/
│   ├── Shell/
│   │   └── ShellWindow.xaml
│   ├── Dialogs/
│   │   ├── SystemMessageDialogView.xaml
│   │   └── SystemMessageDialogView.xaml.cs
│   ├── Startup/
│   │   ├── StartupView.xaml
│   │   ├── MatrixRain.cs
│   │   └── MatrixRainSurface.cs
│   ├── Workspace/
│   │   ├── WorkspaceView.xaml
│   │   ├── WorkspaceMenuView.xaml
│   │   ├── TerminalView.xaml
│   │   └── StatsView.xaml
│   └── Settings/
│       └── SettingsView.xaml
├── ViewModels/
│   ├── Shell/
│   │   └── ShellViewModel.cs
│   ├── Startup/
│   │   └── StartupViewModel.cs
│   ├── Workspace/
│   │   ├── WorkspaceViewModel.cs
│   │   ├── WorkspaceMenuViewModel.cs
│   │   ├── TerminalViewModel.cs
│   │   └── StatsViewModel.cs
│   └── Settings/
│       └── SettingsViewModel.cs
└── Resources/
    ├── Themes/
    │   ├── Dark.xaml
    │   └── Light.xaml
    ├── Styles/
    │   ├── Buttons.xaml
    │   ├── Panels.xaml
    │   └── Typography.xaml
    └── Templates/
        └── ViewTemplates.xaml
```

Use matching namespaces such as `NullByte.Views.Workspace` and `NullByte.ViewModels.Workspace`. Name views and view models after the UI concept they represent; avoid generic prefixes such as `Main` when a feature name is clearer.

Do not create a folder just because it is conventional in other WPF applications. For example, introduce `Controls/` only when the application has reusable custom controls that belong there.

## View and view-model responsibilities

- A view contains XAML layout, bindings, visual states and view-specific presentation resources.
- Code-behind is limited to view-specific UI behavior that genuinely requires a view or WPF element, such as starting a page-scoped animation or setting keyboard focus. It should not become a second place for application behavior.
- A view model exposes bindable presentation state and commands. It adapts application-facing contracts for the view; it does not take ownership of application state or domain rules.
- The shell window hosts the current navigated view model. It remains a composition boundary; its code-behind owns only the visual cross-fade between the startup page and workspace.
- Composite feature views compose child view models through `ContentControl` and implicit data templates. For example, `WorkspaceView` composes the menu, terminal and stats areas.
- A shell-navigated page uses the `Page` suffix on both sides (`<Concept>PageViewModel` / `<Concept>PageView`, e.g. `BotnetPageViewModel`); composed regions hosted inside a page (terminal, stats, workspace menu, journal tab) do not.
- The startup page is the shell's initial content when enabled. Its view model owns the ordered boot-message sequence; its code-behind starts that sequence when the page loads and hosts the visual digital-rain effect.

## UI updates and event-driven state

Prefer reacting to events or observable state changes over polling when keeping the UI up to date.

- Subscribe to the relevant application notifications (for example, `IGame.Views`, `IGame.Events` or a feature-specific observable) and update the view model when a meaningful change is published.
- Avoid timers, repeated queries or dispatcher loops that periodically check whether state has changed. They add unnecessary work and can make the UI lag behind the actual change.
- Keep subscriptions scoped to the lifetime of the consuming view model or service, and dispose/unsubscribe when that owner is disposed or the observed game session is replaced.
- Marshal notifications to the WPF dispatcher when updating properties or collections that are bound to UI elements.
- Use polling only when the underlying source provides no change notification, or when periodic sampling is itself the intended behavior. Keep the interval and lifecycle explicit in those cases.

The UI should remain a consumer of published state and notifications; it must not reach into mutable game state to detect changes.

## Data-template based view resolution

Register the application-wide mapping from view-model types to views in `Resources/Templates/ViewTemplates.xaml`. Keep this mapping declarative and let WPF resolve the view for a view model through implicit `DataTemplate` selection.

The application resource dictionary merges the view templates once. Do not instantiate feature views from navigation services or put view types into Core. Navigation works with view-model types; WPF owns the mapping to concrete views.

A template used only by one view should stay in that view's `UserControl.Resources`. The terminal line template is an example: it is specific to the terminal transcript and should not be promoted to application-wide resources without a second genuine consumer.

## Shared resources and themes

- `Resources/Themes/` contains theme-specific brush and visual values. Keep resource keys consistent between themes so views and styles do not need theme-specific logic.
- `Resources/Styles/` contains reusable control and typography styles, grouped by purpose.
- `Resources/Templates/` contains application-wide data templates that connect view models to views.
- Keep resources local when they have only one owner and are not intended for reuse.

Use `DynamicResource` for theme-dependent brushes so changing the active theme updates existing controls. Keep the merge order in `App.xaml` deliberate: theme brushes are loaded before styles and templates that consume them.

## Dialogs

- Use `IUserDialogService` for user-facing messages initiated by presentation view models; keep MahApps-specific types in the WPF service and views.
- The shell `MetroWindow` registers its `ShellViewModel` through `DialogParticipation.Register`. `WpfUserDialogService` uses that same shell view model as the MahApps dialog context; callers must not pass their own feature view models as contexts, because those objects are not registered with the window.
- All dialog APIs are asynchronous and must be awaited from asynchronous commands. Do not block the UI thread or access the shell window directly from a view model.
- Information, error and confirmation messages use a shared MahApps `CustomDialog` containing `SystemMessageDialogView`. The view owns the NullByte system-message layout, type-specific header/icon, rounded panel, action buttons and Escape handling; `WpfUserDialogService` owns showing, awaiting and hiding the dialog.
- Starting a new game uses `SelectNewGameModeAsync` and `NewGameDialogView`, not a yes/no confirmation. Present Tutorial and Freeplay as side-by-side selectable mode cards with a distinct selected state; Tutorial is selected by default and marked as the recommended starting experience. Keep the autosave-replacement warning visually separate from the mode descriptions. Cancel and Escape return no selection and must leave the current session and autosave untouched. The dialog returns the Core-owned `NewGameMode` contract. The save coordinator maps that selection to the Domain `ProgressionMode` when creating the run; the mode is persisted with the autosave's game state, not as an application preference.
- Confirmation dialogs expose YES and NO actions, focus NO by default, and map Escape to NO. Information and error dialogs expose ACKNOWLEDGE; Escape dismisses them.
- Set the custom dialog host surface background to transparent so MahApps' full-width host does not appear as a horizontal band; the view supplies the visible panel background.
- Custom dialogs receive their own `MetroDialogSettings` from the presentation service, including the active MahApps theme and show/hide animations.
- The focused-activity dialog is the one deliberate exception to the static `IUserDialogService` pattern: its content binds live to `ActiveActivityViewModel` and its lifetime is driven by published activity mode/lifecycle rather than a button result. `IActiveActivityDialogService`/`WpfActiveActivityDialogService` own showing and hiding the single MahApps `CustomDialog` (serialized so early hides still apply); the view model submits the existing Stop/Background commands and the next published view closes the dialog. `ActiveActivityDialogView` reuses the startup `MatrixRainSurface` over a dimmed background, focuses Background as the safe default, and maps Escape to Background. While shown it blocks shell input but the game loop keeps ticking. Activities running in background mode are not dialogs; the stats view shows their heading with a Focus button and details only as a tooltip.

## Application settings and global controls

- `Services/AppSettings.cs` defines persisted user preferences; `ISettingsStore` owns loading and saving them.
- `Services/GameSpeedOptions.cs` is the authoritative list of supported game-speed multipliers. Keep the settings UI and startup validation/normalization on this shared definition rather than duplicating the values. The selected multiplier is persisted through `AppSettings.GameSpeedMultiplier`.
- Settings that affect the running game should be applied immediately through the relevant Core runtime contract, while persistence remains an application concern.
- Shell-wide keyboard shortcuts belong to the shell window so they remain available regardless of which workspace page currently has focus.
- Shell-hosted overlays (such as the debug drawer) are hosted once by `ShellWindow`/`ShellViewModel`, not duplicated per page. Page availability is expressed with a capability marker interface (debug panel: `IDebugPanelHost`, implemented by the Workspace and Editor pages); the shell gates its toggle command on the current page and hides the panel when navigating to a page without the capability.

## Adding a feature

1. Add its view under `Views/<Feature>` and its view model under `ViewModels/<Feature>`.
2. Keep the two namespaces aligned with their folders.
3. Add an implicit view template to `Resources/Templates/ViewTemplates.xaml` when the view model is displayed through a `ContentControl`.
4. Register view-model construction in the WPF composition root (`App.xaml.cs`).
5. Put shared styles in the appropriate resource dictionary only when they have multiple consumers or are clearly application-wide.
6. Keep view-specific templates and presentation details in the owning view.
7. Add or update tests for non-trivial view-model behavior.

The WPF project owns all view resolution and visual composition. Keep application use cases and state in Core, and keep domain rules out of views and view models.
