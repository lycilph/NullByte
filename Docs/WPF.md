# WPF Conventions

The WPF shell was scaffolded in stage 1, gained the first playable terminal UI in stage 2, added terminal script execution in the scripting validation slice and gained a startup boot intro. Keep the following rules as views and view models are added.

## Implemented shell (stage 2 + scripting slice + startup intro)

- `App.xaml.cs` is the composition root: shows `MainWindow`, creates `GameRuntime` and constructs `ScriptHost`, `CommandTerminal` and `MainWindowViewModel` when the startup reveal begins, and disposes subscriptions and the runtime on exit.
- `Terminal/CommandTerminal.cs` is WPF-free. It parses terminal input, dispatches typed Core commands/queries via `IGame` with `Actor.Terminal`, formats immediate results, and exposes an Rx `Notifications` stream for asynchronous messages such as skill level-ups and background script output. `hack` blocks the terminal until its timed operation completes or is canceled and returns the formatted result. `run <path>` reads a script from the current server's filesystem, starts it in the background through `ScriptHost`, and returns immediately; script output and diagnostics arrive through the same notifications stream.
- `ViewModels/MainWindowViewModel.cs` owns observable terminal history, input text, player/clock status and active-operation text. It subscribes to `IGame.Views` and terminal notifications and marshals updates onto the UI synchronization context.
- `MainWindow.xaml` displays player/clock status, a small `REBOOT` button that replays the startup overlay over the current session without recreating the runtime, active operations, terminal output history and an input box with Enter-to-submit; code-behind only handles focus, auto-scrolling, startup input suppression and replay wiring.
- `Startup/StartupOverlay` covers the shell on every launch with a Matrix-rain NB-0001 cold-boot sequence, then fades out to reveal the terminal; any key (except Alt+F4) or click skips straight to the reveal. The rain uses the full glyph alphabet in `MatrixRainElement.GlyphAlphabet` (half-width katakana, Greek, math symbols and digits); configure it in `StartupOverlay.xaml` with `RainColor` (`#RRGGBB`), `Density` (0–1, the fraction of columns carrying streams) and `StreamsPerColumn` (streams per active column, at least 1). `Startup/BootSequence` owns the WPF-free, line-gated reveal timeline (each line waits its gap after the previous line appears, so frame stalls never skip ahead), while `Startup/MatrixRainElement` and the overlay own view-scoped animation and fade-out. `App` creates the game runtime and terminal when the reveal starts, so game time does not advance behind the intro.
- `NullByte.Presentation.Tests` covers the terminal adapter against a real runtime with a fake clock, including blocking manual hacks, non-blocking script execution, background output/diagnostics and waiting inside a script for a timed hack to complete, plus the startup boot timeline and rain configuration.

## Rules

- Never launch the WPF app or any other UI to inspect visuals without the user's explicit approval. Visual inspection is performed by the user.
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
