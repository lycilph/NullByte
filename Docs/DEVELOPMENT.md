# Development

## Prerequisites

- Windows
- .NET 11 SDK
- PowerShell for the commands below

## Commands

Run from the repository root:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet test NullByte.slnx
dotnet format NullByte.slnx --verify-no-changes --severity warn
dotnet run --project NullByte.Presentation
```

Use `dotnet format NullByte.slnx --severity warn` to fix formatting. For a focused change, run the owning test project first (for example `dotnet test NullByte.Core.Tests`), then the full solution when practical.

Do not launch the UI (`dotnet run --project NullByte.Presentation` or a built UI executable) without the user's explicit approval. Visual inspection is the user's responsibility.

CI runs restore, formatting verification, a Release build and tests on Windows.

## Project and test layout

Production projects:

- `NullByte.Core` — state, rules, loop, commands, queries, views, events, progression/narrative, content records.
- `NullByte.ScriptApi` — dependency-free script-facing contracts.
- `NullByte.Scripting` — Roslyn compilation pipeline (includes, analyzers, RAM analysis, cache), script runtime lifecycle and ScriptApi-to-Core adapters.
- `NullByte.Presentation` — WPF host, view models, and adapters for content, saves, settings and integrations.

Tests live with the owning project: `NullByte.Core.Tests`, `NullByte.Scripting.Tests` and `NullByte.Presentation.Tests`. Project references enforce dependency direction; there is no separate architecture-test project.

Shared test setup, fakes and builders live in each test project's `Infrastructure/` folder. Keep one-off setup local. Test names follow `MethodName_StateUnderTest_ExpectedBehavior`. Prefer deterministic fake time over sleeps.

Authored content lives under the repository-root `Content/` folder with a `manifest.json` (`formatVersion: 7`) and section JSON files including `event-rules.json`. Each content JSON file contains one content type; the manifest groups the narrative, activities and network files under nested section objects (`narrative`, `activities`, `network`) and keeps single-file sections as string paths. The Presentation project copies `Content/**/*.json` to its output `Content/` directory, and `NullByte.Presentation/Content/ContentLoader` loads and validates the pack into Core `GameSetup`/`GameContent`/`BalanceConfig`. JSON is authoritative: Core has no in-code starter content, starter setup, default balance values or hardcoded production event rules. Content JSON may include `//` comments; `balance.json` retains the legacy explanatory comments. Core tests keep shared in-code fixtures in `Infrastructure/` including test-only rule definitions; Presentation tests load the checked-in content through `ContentLoader` (copied to their output directory) and use temporary content copies for failure tests. Save snapshots are version `15`; earlier versions are rejected. `Scripts/convert-legacy-content.ps1` deterministically regenerates the checked-in JSON from git tag `v0.8.5` plus retained/harvested content, writes the format-7 manifest with split content files and `eventRules`, and preserves authored `event-rules.json` content; runtime never reads the legacy format. Event rules run on the game-owner loop, so rule tests exercise typed commands/events without an external rule service; parity tests drive the checked-in pack through the normal content loader. The content editor foundation lives in `NullByte.Presentation/ContentEditor` and is WPF/Nodify-free: it provides lossless JSON documents that preserve comments, property order and raw scalar tokens, a manifest workspace, structured diagnostics with line/column and JSON-path locations, unsaved-change tracking, common editor view models, content-type view archetypes (list/form, editable server/augmentation/two-level dialogue graphs, and a Balance comment-grouped table), a catalogue-driven structured event-rule editor, a pure unlock-graph projection/layout/view-model layer, cascade cleanup/confirmation plans for graph edits, and JSON-mode editing with schema-aware validation/completion derived from the content DTO metadata. WPF views (`EventRuleEditorView`, `ContentUnlockGraphView`, `ContentGraphCanvasView`) live in `NullByte.Presentation/Shared/Controls`; Nodify is confined to the unlock-graph and editable-graph views and the existing runtime Network Map. `ContentLoader.LoadDocuments` validates in-memory document maps through the same Core boundary for editor validation. The shell debug drawer's **CONTENT EDITOR** entry opens the hosted editor overlay in the current window; `ContentEditorContentRoot` resolves the writable content root, defaulting to the repository `Content/` folder during development and falling back to the output content directory for packaged runs (`NULLBYTE_CONTENT_ROOT` overrides it).

Authoring workflow: edit definitions in Structured or JSON mode (both mutate the same lossless documents), review the diagnostics panel (errors and warnings show source file, content type, definition, JSON path and line/column where available), then choose **Publish**. The editor blocks publishing while errors exist; warnings require explicit confirmation. Publishing stages the complete document map alongside the active root, copies unchanged assets, validates the staged pack through the normal content loader and Core validation, and atomically swaps directories while retaining and recovering the previous pack on failure or interruption. Do not treat saving an individual JSON file as publishing. Published content takes effect on the next `ContentLoader` load (normally application startup), never by hot-replacing the running game session. Leaving the editor or closing the application with dirty documents requires confirmation; cancelling preserves the in-memory edits.

## Conventions

- Nullable reference types and implicit usings are enabled. Target framework is `net11.0` (Presentation: `net11.0-windows`).
- Keep types small and explicit; avoid speculative abstractions and unrelated cleanup.
- Core handlers validate before mutating, return `CommandResult` rejections for ordinary gameplay errors, perform no I/O and never block.
- No rolling back partial mutation: order validation and mutation so exceptions cannot leave inconsistent state.
- Do not edit generated/build outputs or reintroduce removed legacy projects.
- Prefer one class per file, except one-line records or enums etc. that are closely related

## Workflow

- Use a focused `feature/<slug>` or `fix/<slug>` branch; never work directly on `master`.
- Investigate, clarify and agree on the approach before substantial changes.
- Keep commits scoped to the requested work. Do not push, open a pull request or merge without explicit approval.
- Update the owning living doc when behavior changes. Historical specs live under `Specs/` for design context; do not add new stale specs or history files.
