# NullByte Development Guide

`ARCHITECTURE.md` describes the target boundaries; `WPF_CONVENTIONS.md` documents the presentation-layer folder, XAML and resource conventions; `IMPLEMENTATION_PLAN.md` defines the rebuild milestones. This guide covers the current toolchain and workflow.

## Current baseline

The .NET solution currently contains:

- `NullByte` — WPF application targeting `net11.0-windows`.
- `NullByte.Core` — application-layer project targeting `net11.0`.
- `NullByte.Domain` — dependency-free runtime domain model.
- `NullByte.Content` — authored content definitions and validation.
- `NullByte.ScriptApi` — dependency-free script-facing contract boundary.
- `NullByte.Core.Tests` — application-layer tests, targeting plain `net11.0` and referencing Core only.
- `NullByte.Presentation.Tests` — WPF presentation and integration tests, targeting `net11.0-windows`.
- `Architecture.Tests` — automated architecture tests.
- `NullByte.Content.Tests` — content model and validation tests.
- `NullByte.Domain.Tests` — dependency-free domain model tests.

The WPF application requires Windows and a compatible .NET 11 SDK/runtime. The VS Code extension is maintained separately and is not part of the .NET solution.

## Build and test

Run from the repository root in PowerShell:

```powershell
dotnet restore NullByte.slnx
dotnet build NullByte.slnx
dotnet test NullByte.slnx
dotnet run --project NullByte
```

To verify formatting:

```powershell
dotnet format NullByte.slnx --verify-no-changes --severity warn
```

The CI workflow runs on Windows for the WPF/.NET solution. It restores, verifies formatting, builds in Release and runs the solution's tests. It also builds/tests the VS Code extension on Linux.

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
- Keep game rules out of WPF. Future gameplay behavior belongs in Domain and is invoked through Core.
- Keep filesystem, serialization and external integrations out of Domain and presentation.
- Prefer small, explicit classes over speculative abstractions.
- Use Microsoft.Extensions.Logging for application/Core diagnostics. Core should depend on logging abstractions only; providers are configured by the executable host. Prefer structured fields over interpolated message strings, and avoid per-update informational logging in recurring loops.
- Keep project dependencies aligned with the rules documented in `ARCHITECTURE.md`; `Architecture.Tests` enforces the current layer boundaries using [ArchUnitNET](https://github.com/TNG/ArchUnitNET).

### Test naming

Use the following convention for test method names:

```text
MethodName_StateUnderTest_ExpectedBehavior
```

Use PascalCase for each segment and separate the three segments with underscores. The name should describe the operation, the relevant condition or state, and the observable expected result. For example:

```csharp
Load_FileDoesNotExist_ReturnsDarkThemeByDefault
Validate_ValidNetwork_ReturnsNoErrors
```

Avoid names that merely restate implementation details or use vague expected outcomes.

### Test project infrastructure

Every test project must have an `Infrastructure/` folder for reusable test setup and support code. This can include test harnesses, fixtures, builders, test-data factories, and shared fakes or mocks.

- Keep infrastructure scoped to its test project; do not introduce a shared test utility project without a demonstrated cross-project need.
- Keep one-off setup and helpers in the test class that uses them. Move code into `Infrastructure/` when it is shared by multiple test classes or represents a reusable testing concept.
- Infrastructure contains setup/support code, not test cases or assertions.
- Keep test cases focused on the behavior under test; infrastructure should simplify setup without obscuring the scenario.

## Before changing code

1. Identify whether the change belongs to the current WPF shell or a planned architectural milestone.
2. Read the relevant sections of `ARCHITECTURE.md`, `CODEBASE.md` and `IMPLEMENTATION_PLAN.md`.
3. Inspect the smallest relevant set of source files and tests.
4. Agree on design and acceptance criteria before substantial architectural or player-visible changes.

The repository implementation is authoritative. Documentation describes intent and navigation; update it when the structure or boundaries change.

## Feature workflow

1. Define the intended behavior and its failure cases.
2. Identify the owning layer and the smallest coherent change.
3. Implement incrementally, adding tests at the layer that owns the behavior.
4. Review project references and ensure dependencies point in the intended direction.
5. Run relevant tests, formatting and build checks.
6. Inspect the final diff for unrelated changes.
7. Update documentation when structure, architecture or milestone status changes.

## Testing principles

- Test behavior rather than implementation details.
- Avoid wall-clock delays and environmental dependencies.
- Keep view-model logic testable without launching the full WPF application where practical.
- Add integration coverage when behavior crosses application or infrastructure boundaries.
- As projects are introduced, keep tests close to the owning layer and avoid duplicating lower-level tests.

## AI-assisted development workflow

1. Use the architecture documents to establish boundaries.
2. Use `CODEBASE.md` to identify likely files.
3. Inspect only relevant implementation files and tests.
4. Discuss and confirm design when architecture or player-visible behavior is affected.
5. Implement the smallest coherent change.
6. Run/review relevant tests and inspect the resulting diff.
7. Update documentation if needed.

Never commit without explicit approval. Use feature branches for discrete changes and do not merge to `master` without explicit approval.
