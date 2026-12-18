# NullByte

An incremental hacking game being rebuilt as a WPF application. The original console implementation is preserved on the `Version0_8` release/reference branch; it is not part of the new development line.

The current development line is a runnable WPF game with an owner-thread command pipeline, fixed-step simulation and game clock, timed gameplay operations, authored progression and capabilities, narrative delivery and journal, Roslyn scripting, versioned save/restore with named slots and autosave, a metadata-driven terminal command framework, and a completed external integration with a standalone VS Code extension. Milestones M1–M9 and M11 are complete; M10 and M12 remain planned. See `ROADMAP.md` for current milestone status.

## Game concept and design pillars

NullByte is a text-driven incremental hacking game. The player begins with manual commands, builds passive income and infrastructure, and progressively automates gameplay by writing C# scripts against the game's scripting API. Scripting is a core gameplay activity: the progression from manual work to increasingly capable automation is central to the experience.

The enduring design principles are:

1. **Scripting is central to progression.** Better programs and automation, rather than faster clicking, drive long-term progress.
2. **Manual and scripted actions share gameplay rules.** Scripts automate the same underlying actions available through the game's manual interfaces.
3. **Simulation has clear ownership.** Mutable game state is owned by the game runtime; external consumers use commands and immutable published views.
4. **Build capability progressively.** The player should be introduced to complexity and automation over time without preventing future gameplay systems from fitting into the design.

These are product-level principles, not a specification of current implementation details. Current behavior is defined by the implementation, tests, and living documentation below.

## Documentation

| File | Purpose |
|---|---|
| `ARCHITECTURE.md` | Current architectural boundaries, runtime contracts and design rules |
| `WPF_CONVENTIONS.md` | WPF view, view-model, XAML resource and template organization |
| `CODEBASE.md` | Current repository map and where to look first |
| `DECISIONS.md` | Architectural decisions and their rationale, including historical context |
| `DEVELOPMENT.md` | Build/test commands, conventions, diagnostics and development workflow |
| `ROADMAP.md` | Single source for milestone status, scope and acceptance criteria |
| `NARRATIVE.md` | Narrative direction, setting and authored story reference |
| `AGENTS.md` | Agent guidance and essential project workflow rules |

## Specifications

### Current

| File | Purpose |
|---|---|
| `SCRIPT_OUTPUT_SPECIFICATION.md` | Living specification for script-output semantics |
| `NETWORK_MAP_SPECIFICATION.md` | Living proposal for the network-map redesign |
| `SCRIPT_COMMUNICATION_SPECIFICATION.md` | Living draft for inter-script communication; decisions remain subject to review |
| `CODE_COMPLETION_SPECIFICATION.md` | Living specification and implementation phases for shared Roslyn language intelligence across the built-in and future external editors |

### Historical

| File | Purpose |
|---|---|
| `M8_SPECIFICATION.md` | Historical design record: implemented M8 progression/facts/narrative runtime |
| `EDITOR_SPECIFICATION.md` | Historical design record: implemented built-in editor |
| `REFACTORING_SPECIFICATION.md` | Historical design record: completed vocabulary refactoring |
| `LEGACY_GAP_ANALYSIS.md` | Historical M9-baseline comparison with Version0_8; not maintained |
| `M11_SPECIFICATION.md` | Historical M11 external-integration design and acceptance record; implementation is complete |

Historical specifications are retained for traceability and rationale; they are not maintained as descriptions of current behavior. For current behavior, consult the implementation, tests and living documentation.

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
