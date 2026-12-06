# NullByte

An incremental hacking game being rebuilt as a WPF application. The original console implementation is preserved on the `Version0_8` release/reference branch; it is not part of the new development line.

The current development line has a runnable WPF shell with MVVM views and view models, an application-owned terminal slice in `NullByte.Core`, and separate architectural projects for Domain, Content and ScriptApi. The M1 game-runtime command pipeline is implemented; tick processing, timed gameplay and the first terminal/script gameplay slice are planned in M2–M4.

## Documentation

| File | Purpose |
|---|---|
| `NullByte Game Design Document.md` | Vision, pillars, scope and detailed game design |
| `IMPLEMENTATION_PLAN.md` | Repository cleanup, target architecture and WPF rebuild roadmap |
| `ARCHITECTURE.md` | Target layering, responsibilities and architectural rules |
| `WPF_CONVENTIONS.md` | WPF view, view-model, XAML resource and template organization |
| `CODEBASE.md` | Current repository map and where to look first |
| `DECISIONS.md` | Current architectural decisions and clearly labelled legacy context |
| `DEVELOPMENT.md` | Build/test commands, conventions and development workflow |
| `ROADMAP.md` | Status of the new implementation milestones |
| `NARRATIVE.md` | Narrative direction and story reference material |

## Build and run

The WPF application targets .NET 11 for Windows:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet run --project NullByte
```

Run the current test project with:

```powershell
dotnet test NullByte.slnx
```

See `DEVELOPMENT.md` for platform requirements, CI and the separately maintained VS Code extension.
