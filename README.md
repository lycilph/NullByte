# NullByte

An incremental hacking game being rebuilt as a WPF application. The original console implementation is preserved on the `Version0_8` release/reference branch; it is not part of the new development line.

The current development line is a runnable WPF game with an owner-thread command pipeline, fixed-step simulation and game clock, timed gameplay operations, a minimal Roslyn scripting slice, versioned save/restore with named slots and autosave, and a metadata-driven terminal command framework. Runtime milestones M1–M6 are complete; M7 gameplay porting is in progress. M7.1 network discovery/navigation is implemented, and M7.2 adds player skill experience, server-action formulas and mechanics, and timed hack integration.

## Documentation

| File | Purpose |
|---|---|
| `NullByte Game Design Document.md` | Vision, pillars, scope and detailed game design |
| `IMPLEMENTATION_PLAN.md` | Detailed implementation milestones, scope and acceptance criteria |
| `ARCHITECTURE.md` | Target layering, responsibilities and architectural rules |
| `WPF_CONVENTIONS.md` | WPF view, view-model, XAML resource and template organization |
| `CODEBASE.md` | Current repository map and where to look first |
| `DECISIONS.md` | Current architectural decisions and clearly labelled legacy context |
| `DEVELOPMENT.md` | Build/test commands, conventions and development workflow, including local builds through ChatGPT |
| `ROADMAP.md` | Status of the new implementation milestones |
| `NARRATIVE.md` | Narrative direction and story reference material |

## Build and run

The WPF application targets .NET 11 for Windows:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet run --project NullByte.Presentation
```

Run the current test project with:

```powershell
dotnet test NullByte.slnx
```

See `DEVELOPMENT.md` for platform requirements, CI, local builds through ChatGPT and the separately maintained VS Code extension.
