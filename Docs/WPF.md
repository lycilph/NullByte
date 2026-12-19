# WPF Conventions

The WPF shell was scaffolded in stage 1, gained the first playable terminal UI in stage 2 and added terminal script execution in the scripting validation slice. Keep the following rules as views and view models are added.

## Implemented shell (stage 2 + scripting slice)

- `App.xaml.cs` is the composition root: creates `GameRuntime`, constructs `ScriptHost`, `CommandTerminal` and `MainWindowViewModel`, shows `MainWindow`, and disposes subscriptions and the runtime on exit.
- `Terminal/CommandTerminal.cs` is WPF-free. It parses terminal input, dispatches typed Core commands/queries via `IGame` with `Actor.Terminal`, formats immediate results, and exposes an Rx `Notifications` stream for asynchronous event messages such as hack completion and skill level-ups. `run <path>` reads a script from the current server's filesystem, executes it through `ScriptHost`, and formats script output and diagnostics.
- `ViewModels/MainWindowViewModel.cs` owns observable terminal history, input text, player/clock status and active-operation text. It subscribes to `IGame.Views` and terminal notifications and marshals updates onto the UI synchronization context.
- `MainWindow.xaml` displays player/clock status, active operations, terminal output history and an input box with Enter-to-submit; code-behind only handles focus and auto-scrolling.
- `NullByte.Presentation.Tests` covers the terminal adapter against a real runtime with a fake clock, including script output, diagnostics and waiting for a scripted hack to complete.

## Rules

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
