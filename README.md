# NullByte

NullByte is a text-driven incremental hacking game for Windows, rebuilt as a WPF application around a fixed-step, single-owner game loop. The player starts as a newly initialized AI (NB-0001), operates through a terminal, builds passive income and infrastructure, and progressively automates gameplay with C# scripts.

## Design pillars

1. **Scripting is central to progression.** Better programs and automation, not faster clicking, drive long-term progress.
2. **Manual and scripted actions share the same rules.** Scripts automate the same actions available through manual interfaces.
3. **Simulation has one owner.** Only the game loop mutates state; everything else sends typed commands or reads immutable views/queries.
4. **Capability is built progressively.** New systems unlock over time without blocking future ones from fitting in.

## Repository status

This branch (`feature/simplified-rewrite`) is a greenfield rewrite. The old runtime and documentation were removed and remain in git history.

- **Stage 1 (implemented):** four-project layout, core contracts, synchronous fixed-step engine, owner-thread loop, Rx view/event streams and a small money command/query/event slice.
- **Stage 2 (implemented):** starter network and servers, scan/connect/home, per-server virtual filesystem, deterministic hacking with timed operations and skill leveling, simulation speed/pause, terminal parser/dispatcher and a minimal WPF shell.
- **Scripting validation slice (implemented):** dependency-free script API, Roslyn compilation and off-loop script host, `Actor.Script` command/query adapter, operation cancellation, terminal `run <path>` and a starter `scripts/hello.cs`.
- **Content loading slice (implemented):** authoritative JSON content pack under `Content/` with strict Presentation loader/validation for narrative, study, factions, augmentations, hardware, programs, balance and network/port/seed definitions.
- **Network server model slice (implemented):** supported/required ports, root/backdoor state, grow/weaken/backdoor timed operations, port-opening programs, and terminal/ScriptApi adapters.
- **Next stages:** remaining progression/narrative systems and gameplay (stage 4).

The agreed target design is in `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md`; living documentation describes implemented behavior as it lands.

## Documentation

| File | Purpose |
|---|---|
| `Docs/ARCHITECTURE.md` | Project boundaries, runtime contracts, loop, views, events and planned model |\n| `Docs/architecture/README.md` | Visual architecture index, milestone tracker and Mermaid conventions |
| `Docs/GAMEPLAY.md` | Progression, narrative, rules and content model |
| `Docs/DEVELOPMENT.md` | Build/test/format commands, conventions and workflow |
| `Docs/DESIGN.md` | Game feel, narrative tone and content principles |
| `Docs/WPF.md` | UI conventions as the WPF shell grows |
| `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md` | Active rewrite specification, retired as stages land |

## Build and run

Requires Windows and the .NET 11 SDK:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet test NullByte.slnx
dotnet run --project NullByte.Presentation
```
