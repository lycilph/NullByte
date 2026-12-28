# NullByte

NullByte is a text-driven incremental hacking game for Windows, rebuilt as a WPF application around a fixed-step, single-owner game loop. The player starts as a newly initialized AI (NB-0001), operates through a terminal, builds passive income and infrastructure, and progressively automates gameplay with C# scripts.

## Design pillars

1. **Scripting is central to progression.** Better programs and automation, not faster clicking, drive long-term progress.
2. **Manual and scripted actions share the same rules.** Scripts automate the same actions available through manual interfaces.
3. **Simulation has one owner.** Only the game loop mutates state; everything else sends typed commands or reads immutable views/queries.
4. **Capability is built progressively.** New systems unlock over time without blocking future ones from fitting in.

## Repository status

This branch is a greenfield rewrite. The old runtime and documentation were removed and remain in git history.

- **Core and loop:** four-project layout, owner-thread fixed-step runtime, typed commands/queries/events, immutable views and snapshots, Rx publication and strict snapshot persistence.
- **World and progression:** authoritative JSON content pack under `Content/`, deterministic network and servers, virtual filesystem, hacking/grow/weaken/backdoor, port-opening programs, botnet, cloud servers, skills, study/training/company/crime activities, factions, augmentations, hardware, narrative, dialogue, discoveries and capability unlocks.
- **Scripting runtime:** full structured `ScriptApi` surface with `[RamCost]` metadata, Roslyn compilation with `#include` resolution, security/cooperative-loop analyzers, static RAM analysis and content-addressed caching, Core-owned script processes/RAM/process storage, terminal `run`/`mem`/`free`/`ps`/`kill`/`killall`, and snapshot v15 save/load/startup restart of running scripts.
- **Presentation:** classic and Enhanced WPF shells over a shared terminal surface, startup intro, completion, strict save/content loading and lifecycle wiring.

Living documentation in `Docs/` describes current implemented behavior. The specs in `Specs/` are retained as historical design records; `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md` is the original rewrite proposal.

## Documentation

| File | Purpose |
|---|---|
| `Docs/ARCHITECTURE.md` | Project boundaries, runtime contracts, loop, views, events and planned model |
| `Docs/GAMEPLAY.md` | Progression, narrative, rules and content model |
| `Docs/DEVELOPMENT.md` | Build/test/format commands, conventions and workflow |
| `Docs/DESIGN.md` | Game feel, narrative tone and content principles |
| `Docs/WPF.md` | UI conventions as the WPF shell grows |
| `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md` | Historical rewrite proposal retained for context |

## Build and run

Requires Windows and the .NET 11 SDK:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet test NullByte.slnx
dotnet run --project NullByte.Presentation
```
