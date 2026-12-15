# NullByte

An incremental hacking game being rebuilt as a WPF application. The original console implementation is preserved on the `Version0_8` release/reference branch; it is not part of the new development line.

The current development line is a runnable WPF game with an owner-thread command pipeline, fixed-step simulation and game clock, timed gameplay operations, authored progression and capabilities, narrative delivery and journal, Roslyn scripting, versioned save/restore with named slots and autosave, and a metadata-driven terminal command framework. Milestones M1–M9 are complete (including the M8 progression/facts/narrative runtime); see `ROADMAP.md` for milestone status.

## Documentation

| File | Purpose |
|---|---|
| `README.md` | Project overview, documentation index and build/run commands (this file) |
| `NullByte Game Design Document.md` | Vision, pillars, scope and detailed game design |
| `IMPLEMENTATION_PLAN.md` | Detailed implementation milestones, scope and acceptance criteria |
| `ARCHITECTURE.md` | Target layering, responsibilities and architectural rules |
| `WPF_CONVENTIONS.md` | WPF view, view-model, XAML resource and template organization |
| `CODEBASE.md` | Current repository map and where to look first |
| `DECISIONS.md` | Current architectural decisions and clearly labelled legacy context |
| `DEVELOPMENT.md` | Build/test commands, conventions and development workflow, including local builds through ChatGPT |
| `ROADMAP.md` | Status of the new implementation milestones |
| `NARRATIVE.md` | Narrative direction and story reference material |
| `AGENTS.md` | Agent guidance: project boundaries, runtime rules and workflow |
| `M8_SPECIFICATION.md` | M8 progression/facts/narrative design (complete; historical record) |
| `EDITOR_SPECIFICATION.md` | Built-in editor specification (implemented; historical record) |
| `SCRIPT_OUTPUT_SPECIFICATION.md` | Planned script-output semantics (not yet implemented) |
| `NETWORK_MAP_SPECIFICATION.md` | Planned network-map redesign (not yet implemented) |
| `SCRIPT_COMMUNICATION_SPECIFICATION.md` | Proposed inter-script queues (draft, undecided) |
| `REFACTORING_SPECIFICATION.md` | Vocabulary specification (complete; see DECISIONS ##54) |
| `LEGACY_GAP_ANALYSIS.md` | Point-in-time M9 legacy-gap snapshot (superseded by M8 completion) |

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
