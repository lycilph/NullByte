# NullByte Development Guide

`ARCHITECTURE.md` describes project boundaries and the agreed game-runtime design; `WPF_CONVENTIONS.md` documents presentation organization; `IMPLEMENTATION_PLAN.md` defines the new runtime milestones. This guide covers the current toolchain and workflow.

## Current baseline

The .NET solution contains:

- `NullByte.Presentation` — WPF application targeting `net11.0-windows`.
- `NullByte.Core` — application-layer contracts and terminal/persistence boundaries, targeting `net11.0`.
- `NullByte.Domain` — dependency-independent runtime domain model.
- `NullByte.Content` — authored content definitions and validation.
- `NullByte.ScriptApi` — script-facing contract boundary.
- `NullByte.Scripting` — Roslyn compiler, collectible script loader and runtime adapter.
- `NullByte.Infrastructure` — persistence and content-loading adapters.
- `NullByte.Core.Tests`, `NullByte.Domain.Tests`, `NullByte.Content.Tests`, `NullByte.Infrastructure.Tests`, `NullByte.Presentation.Tests`, `NullByte.Scripting.Tests` and `Architecture.Tests`.

The new game runtime foundation milestones M1–M6 are complete. M7 ports legacy gameplay into the new Domain/Core runtime; M7.1 network discovery/navigation is complete, and M7.2 server-action work is in progress. M7.2 currently includes six-skill experience, shared balance/skill/server-action formulas, Hack/Grow/Weaken/Backdoor Domain mechanics, and timed Hack/Analyze integration. Progression and narrative runtime is M8. See CODEBASE.md for the current source map. The WPF application requires Windows and a compatible .NET 11 SDK/runtime. The VS Code extension is maintained separately and is not part of the .NET solution.

## Build and test

Run from the repository root in PowerShell:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet test NullByte.slnx
dotnet run --project NullByte.Presentation
```

To verify formatting:

```powershell
dotnet format NullByte.slnx --verify-no-changes --severity warn
```

The current `.github/workflows/ci.yml` runs restore, formatting verification, build and tests for the .NET solution on Windows. It does not run the separately maintained VS Code extension.

## VS Code extension

The extension under `NullByte.vscode/` is separate from the .NET solution:

```powershell
cd NullByte.vscode
npm ci
npm test
npm run package
```

It is preserved from the previous game implementation. It is not currently integrated with the new WPF application; do not assume the old protocol is supported by the new host.

## Conventions

- Nullable reference types and implicit usings are enabled in the .NET projects.
- Use CommunityToolkit.Mvvm for view-model notifications and commands where appropriate.
- Follow `WPF_CONVENTIONS.md` when adding or reorganizing views, view models, data templates and shared resources.
- Keep views focused on presentation and bindings; put presentation state and interaction commands in view models.
- Keep game rules out of WPF. Gameplay behavior belongs in Domain and is invoked through Core.
- Keep filesystem, serialization and external integrations out of Domain and presentation.
- Core owns application orchestration and the game API; it must not depend on WPF or Infrastructure.
- Domain remains synchronous and thread-agnostic. Only the Core game owner mutates live state; external consumers receive immutable snapshots.
- Keep handlers synchronous and free of I/O, awaits and observer callbacks.
- Prefer small, explicit classes over speculative abstractions.
- Use Microsoft.Extensions.Logging abstractions in Core; configure providers at the executable host. Prefer structured fields and avoid routine per-tick informational logging.
- Keep project dependencies aligned with `ARCHITECTURE.md`; `Architecture.Tests` enforces layer boundaries using ArchUnitNET.

### Test naming

Use the convention:

```text
MethodName_StateUnderTest_ExpectedBehavior
```

Use PascalCase for each segment and separate the three segments with underscores. Describe the operation, relevant condition/state and observable expected behavior.

### Test project infrastructure

Every test project must have an `Infrastructure/` folder for reusable test setup and support code, such as harnesses, fixtures, builders, test-data factories and shared fakes.

- Keep infrastructure scoped to its test project; do not introduce a shared test utility project without a demonstrated cross-project need.
- Keep one-off setup in the test class that uses it.
- Infrastructure contains setup/support code, not test cases or assertions.
- Keep tests focused on observable behavior.

## Documentation and GitHub wiki

- The selected root-level Markdown files are the source of truth for project documentation.
- The `wiki/` folder is generated output. The `.github/workflows/wiki.yml` workflow copies the published root-level Markdown files into `wiki/` and then publishes the changes to the GitHub wiki.
- **Do not edit or update files under `wiki/` manually.** Make documentation changes to the root-level source files only and let the workflow regenerate and publish the wiki copy.

## Before changing code

1. Identify whether the change belongs to the WPF shell, an existing foundation or a planned runtime milestone.
2. Read the relevant sections of `ARCHITECTURE.md`, `CODEBASE.md` and `IMPLEMENTATION_PLAN.md`.
3. Inspect the smallest relevant set of source files and tests.
4. Agree on design and acceptance criteria before substantial architectural or player-visible changes.

The repository implementation is authoritative. Documentation describes intent and navigation; update it when structure or boundaries change.

## Feature workflow

1. Define intended behavior and failure cases.
2. Identify the owning layer and smallest coherent change.
3. Implement incrementally, adding tests at the layer that owns behavior.
4. Review project references and enforce dependency direction.
5. Run relevant tests, formatting and build checks.
6. Inspect the final diff for unrelated changes.
7. Update documentation when structure, architecture or milestone status changes.

## AI-assisted development workflow

1. Use architecture documents to establish boundaries.
2. Use `CODEBASE.md` to identify likely files.
3. Inspect relevant implementation files and tests.
4. Discuss and confirm design when architecture or player-visible behavior is affected.
5. Implement the smallest coherent change.
6. Run/review relevant tests and inspect the resulting diff.
7. Update documentation if needed.

Use feature branches for discrete changes. Never merge to `master` without explicit user approval.
