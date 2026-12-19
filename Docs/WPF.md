# WPF Conventions

The WPF shell is scaffolded in stage 1 and grows from stage 2. Keep the following rules as views and view models are added.

- Views own layout, bindings and visual presentation; view models adapt Core views/queries and submit commands. Neither owns game rules or accesses mutable game state.
- Bind to immutable `GameView` sections through Rx and submit typed commands/queries through `IGame`/`IGameSession`.
- Use CommunityToolkit.Mvvm for observable properties and commands, MahApps for the shell/dialogs, AvalonEdit for code editing and Nodify for node views where they earn their place.
- Keep code-behind limited to WPF behavior that needs a view or element (focus, view-scoped animation).
- Register view-model-to-view mappings through shared data templates. Keep view resolution in WPF, not Core.
- Keep theme-aware brushes in theme dictionaries and use `DynamicResource` for theme-responsive values.
- Keep MahApps-specific dialog and window types inside WPF adapters; view models use application-facing dialog abstractions.
- Keep shell-wide shortcuts at the shell level and resources inside `NullByte.Presentation` (no separate resources assembly).
- Long-lived consumers subscribe through the session and must not retain a stale game runtime across load/replacement.
- Do not add folders, services or abstractions solely because they are common in other WPF apps; add them for concrete reuse or responsibility.
