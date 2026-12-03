# NullByte

An incremental hacking game in C#. The new development direction replaces the original console host with a WPF application. The previous implementation is preserved on the `Version0_8` release branch as a reference baseline.

## Documentation

| File | Purpose |
|---|---|
| `NullByte Game Design Document.md` | Vision, pillars, scope and detailed game design |
| `IMPLEMENTATION_PLAN.md` | Repository cleanup, target architecture and preliminary WPF rebuild roadmap |
| `ARCHITECTURE.md` | Layering, ownership rules and architectural principles |
| `CODEBASE.md` | Map of where to look first when changing a feature |
| `DECISIONS.md` | Why the important architectural decisions were made |
| `DEVELOPMENT.md` | Build/test commands, conventions and development workflow |
| `ROADMAP.md` | Current implementation milestones |
| `NARRATIVE.md` | Narrative direction and story reference material |

## Build and run

```text
dotnet build NullByte.slnx
dotnet run --project NullByte
```

See `DEVELOPMENT.md` for tests, the VS Code extension and platform notes.
