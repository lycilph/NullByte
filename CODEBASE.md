# NullByte Codebase Map

## Purpose

This file maps the repository as it exists on the new WPF development line. It is intentionally not a map of the previous console implementation. For the target architecture and future projects, see `ARCHITECTURE.md` and `IMPLEMENTATION_PLAN.md`.

## Current repository structure

```text
/
├── .github/workflows/       CI and wiki workflows
├── NullByte.slnx            solution
├── NullByte/                WPF application and presentation
│   ├── App.xaml             WPF application resources/startup
│   ├── App.xaml.cs          composition root and startup code
│   ├── Views/               WPF views and code-behind
│   └── ViewModels/          MVVM presentation projections
├── NullByte.Application/    application-facing state and use cases
│   └── Terminal/            terminal session contract and implementation
├── NullByte.Tests/          .NET test project
├── NullByte.vscode/         separately maintained VS Code extension
├── Scripts/                 repository scripts (format verification)
├── wiki/                    wiki source/reference documents
├── IMPLEMENTATION_PLAN.md   rebuild plan and milestones
└── *.md                     project documentation and design references
```

The `src/` and `Test/` folders shown in the solution are virtual solution folders; they are not physical directories.

## .NET solution

The current solution contains three projects:

| Project | Current responsibility |
|---|---|
| `NullByte` | WPF executable, presentation and composition root |
| `NullByte.Application` | Application-owned terminal session state and its contract |
| `NullByte.Tests` | Tests for application behavior and WPF presentation projections |

The WPF project targets `net11.0-windows`, enables WPF and uses CommunityToolkit.Mvvm. `NullByte.Application` targets `net11.0` and has no WPF dependency.

There is not yet a game runtime or domain model in this development line. Domain, Content, ScriptApi and Infrastructure remain planned architecture boundaries described in `IMPLEMENTATION_PLAN.md`.

## WPF application

### Startup and resources

- `App.xaml` — application-level resources and startup configuration.
- `App.xaml.cs` — application startup code.
- `AssemblyInfo.cs` — assembly-level attributes.

### Views

Look in `NullByte/Views` for the WPF views:

- `ShellWindow.xaml` and code-behind — application window.
- `MainView.xaml` and code-behind — main view composition.
- `MainMenuView.xaml` — menu presentation.
- `MainStatsView.xaml` — stats presentation.
- `MainTerminalViewModel.xaml` — terminal-related view (check the filename when navigating; it currently uses a ViewModel suffix).

### View models

Look in `NullByte/ViewModels`:

- `ShellViewModel.cs`
- `MainViewModel.cs`
- `MainMenuViewModel.cs`
- `MainStatsViewModel.cs`
- `MainTerminalViewModel.cs`

These are presentation models for the shell. `MainTerminalViewModel` projects the application-owned terminal session into bindable line models; the transcript and prompt are not initialized in the view model. The session is not yet connected to a game runtime.

## Application layer

`NullByte.Application/Terminal` contains the first application-owned capability:

- `ITerminalSession.cs` — terminal session contract, transcript snapshot and output notification.
- `TerminalSession.cs` — initial prompt and transcript, plus transcript updates.
- `TerminalOutputEntry.cs` — presentation-independent output text and semantic kind.

The project targets plain .NET and has no WPF dependency. It does not yet parse or execute commands.

## Tests

`NullByte.Tests` covers the application terminal session and its projection into the WPF view model. Keep test helpers in a dedicated `Infrastructure/` folder when shared setup emerges.

## VS Code extension

`NullByte.vscode/` is retained outside the .NET solution. It is not currently connected to the new WPF application. Its source includes the extension activation, protocol client, virtual filesystem, commands and language features from the previous integration. Treat it as a preserved reference until a new application-level integration contract is designed.

Build and test it separately from the .NET solution; see `DEVELOPMENT.md`.

## Design and reference material

- `NullByte Game Design Document.md` — game vision, mechanics and design reference.
- `NARRATIVE.md` — narrative direction and story reference.
- `IMPLEMENTATION_PLAN.md` — cleanup decisions, target architecture and implementation milestones.
- `wiki/` — retained wiki material; check whether a page describes the old implementation before treating it as current guidance.

## Where to look by task

### WPF shell or layout

1. Relevant view in `NullByte/Views`.
2. Its view model in `NullByte/ViewModels`.
3. Shared resources and startup in `App.xaml` / `App.xaml.cs`.

### Presentation behavior

1. Relevant view model.
2. Bound view and command bindings.
3. Tests in `NullByte.Tests` (add focused tests as behavior becomes non-trivial).

### Build, formatting or CI

1. `NullByte.slnx`.
2. `.github/workflows/ci.yml`.
3. `Scripts/check-formatting.ps1`.
4. `global.json` (test runner configuration).

### Future gameplay or architecture work

Start with `ARCHITECTURE.md` and the relevant milestone in `IMPLEMENTATION_PLAN.md`. Do not assume the previous Core/ConsoleUI organization remains the target design.

## Context-loading rule

For a normal change, read:

1. `ARCHITECTURE.md`
2. The relevant section of this file.
3. The current implementation and its tests.
4. `DECISIONS.md` if an architectural choice is involved.
5. The relevant milestone in `IMPLEMENTATION_PLAN.md` for planned work.

Avoid loading the entire repository unless a cross-cutting investigation genuinely requires it.
