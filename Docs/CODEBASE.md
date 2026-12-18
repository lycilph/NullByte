# NullByte Codebase Map

## Purpose

This document maps the repository as it exists on the current WPF development line. It is a navigation aid, not a claim that planned runtime components already exist. For target design see `ARCHITECTURE.md`; for milestone scope and acceptance criteria see `ROADMAP.md`.

## Current repository structure

```text
/
├── .github/workflows/          CI, wiki publication and VS Code extension validation
├── NullByte.slnx               solution
├── NullByte.Presentation/      WPF application and presentation
│   ├── App.xaml(.cs)            resources and composition root
│   ├── Views/                   feature-organized WPF views
│   ├── ViewModels/              MVVM presentation projections
│   ├── Services/                application settings, theme and presentation services
│   └── Resources/               themes, styles and templates
├── NullByte.Core/              application contracts and use cases
│   ├── Terminal/                terminal session, dispatcher and command framework
│   ├── Lifecycle/               application-lifetime abstraction
│   ├── Persistence/             save contracts, models, capture, restoration and coordination
│   ├── Integrations/            external-editor application operations and host lifecycle contracts
│   ├── GameRuntime/             game owner and focused runtime subsystems
│   └── Gameplay/                game factory, initial-world contracts, typed commands and randomness
├── NullByte.Domain/            runtime domain model
├── NullByte.Content/           authored network/activity/progression/narrative definitions and validation
├── NullByte.ScriptApi/          script-facing contract boundary
├── NullByte.Scripting/          Roslyn compiler, collectible loader and script host
├── NullByte.Infrastructure/    external adapters and persistence mechanics
│   ├── Content/                 authored network/activity/progression catalog adapters
│   ├── Integrations/            loopback WebSocket transport, protocol dispatch and discovery
│   └── Persistence/             Serialization/, Migration/ and Storage/
├── NullByte.Core.Tests/        Core runtime and application-use-case tests
├── NullByte.Domain.Tests/      domain behavior tests
├── NullByte.Content.Tests/     authored-content validation tests
├── NullByte.Infrastructure.Tests/ infrastructure tests
├── NullByte.Presentation.Tests/ WPF presentation/integration tests
├── NullByte.Scripting.Tests/    Roslyn compilation and script runtime tests
├── Architecture.Tests/         dependency architecture tests
├── NullByte.vscode/             standalone TypeScript VS Code extension and its own CI
│   ├── src/                      protocol client, discovery, virtual multi-server filesystem and language providers
│   └── test/                     Node.js unit tests and VS Code Extension Host regression tests
├── Scripts/                     repository scripts
├── wiki/                        generated/published wiki source copy
└── *.md                         architecture and project documentation
```

The solution's `src/` and `Test/` folders, where present, are virtual solution folders rather than physical directories.

## Project responsibilities

| Project | Current contents/responsibility |
|---|---|
| `NullByte.Presentation` | WPF executable, presentation, navigation, application settings/services and composition root |
| `NullByte.Core` | Active game-session ownership, terminal session/dispatcher, save coordinator/snapshot/store contracts, command pipeline, fixed-step clock, timed-operation lifecycle and external-integration application contracts |
| `NullByte.Domain` | GameState, Player, Network, Server, ServerId, typed `IGameFact` contract and simulation coordinator |
| `NullByte.Content` | Authored network, activity and progression definitions, conditions and validation |
| `NullByte.ScriptApi` | Script-facing `IScriptApi` root, focused server/network/process sub-API contracts and immutable result DTOs |
| `NullByte.Scripting` | Roslyn compilation, generated entry point, collectible assembly loading, execution lifecycle and Core adapter |
| `NullByte.Infrastructure` | Versioned save serializer/storage, validated authored content providers and loopback external-integration WebSocket host |
| `NullByte.vscode` | Independently built TypeScript extension: discovery/authentication, reconnect lifecycle, virtual game filesystem and language providers |
| `NullByte.Core.Tests` | GameRuntime contracts, concurrency, FIFO, owner-thread, cancellation, clock and simulation-loop tests |
| `NullByte.Domain.Tests` | Domain invariants and state-transition tests |
| `NullByte.Content.Tests` | Content validation tests |
| `NullByte.Infrastructure.Tests` | Persistence, content-loading and external-integration transport tests |
| `NullByte.Presentation.Tests` | WPF view-model and presentation integration tests |
| `NullByte.Scripting.Tests` | C# compilation, API execution, awaited gameplay and output tests |
| `Architecture.Tests` | Automated project dependency rules |

The WPF project targets Windows. Core and Domain are plain .NET projects and must remain independent of WPF.

## External integration

The TypeScript extension lives outside the .NET solution and is validated by `.github/workflows/vscode-extension.yml`. It reads the per-start discovery document from the current user's local application-data directory, authenticates to the loopback WebSocket host, negotiates `nullbyte.external` protocol version 1.3, and reconnects when the game integration is stopped or restarted.

The Settings page offers a **Launch VS Code** button while the integration is running. A presentation launcher resolves `code` on `PATH` and sends the `vscode://nullbyte.nullbyte-vscode/launch` URI, which the extension handles as an explicit connect request and replaces the current window's workspace with the `nullbyte:/` root; launch failures are reported through the settings dialog.

The host binds to loopback, uses a per-start bearer credential, rejects non-loopback peer addresses and non-loopback HTTP(S) Origin headers, tracks connection handlers through shutdown, and cancels in-flight session requests on disconnect. The extension registers a `nullbyte:` virtual filesystem for a connected game server. File writes use the game's expected modification timestamp/create-only contract. Game `FileChangedEvent` values are forwarded as `files.changed` notifications so the Explorer updates without reopening files; active game-session replacement is forwarded as `workspace.reset`. C# completion, hover, signature help, definition and compiler/analyzer diagnostics are delegated to the game's language service. The extension publishes debounced diagnostics for open `.cx` documents and their included files to VS Code's Problems collection, retaining source ranges, severity and diagnostic IDs. The completed milestone's design decisions, implementation sequence, test coverage and acceptance record are retained in the historical [M11_SPECIFICATION.md](M11_SPECIFICATION.md). Current implementation details in this file and the source code take precedence.
