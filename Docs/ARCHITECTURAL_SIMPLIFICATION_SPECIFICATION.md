# Architectural Simplification and Code Organization Specification

**Status:** Proposed  
**Scope:** Repository-wide architectural review and targeted refactoring  
**Target:** Current NullByte architecture on `master`

## 1. Purpose

This specification defines a controlled review and simplification of the existing codebase. The objective is to reduce unnecessary complexity, clarify concepts whose names or responsibilities have become overloaded, and make the source tree easier to navigate.

This is not a mandate to split every large class, introduce additional layers, or redesign established architecture. Each proposed change must demonstrate a concrete improvement in responsibility boundaries, terminology, cohesion, testability, or discoverability.

## 2. Principles

1. **Simplify before abstracting.** Prefer direct code and clear ownership over speculative frameworks, wrappers, interfaces, or indirection.
2. **Preserve meaningful boundaries.** Existing project boundaries and established runtime contracts should remain unless evidence shows they are actively harmful.
3. **Organize around concepts.** Namespaces and folders should communicate the gameplay or presentation concern they contain.
4. **Separate distinct responsibilities, not arbitrary line counts.** A large class is a review signal, not automatic proof of a design problem.
5. **Use precise terminology.** A type should have a name that reflects the responsibility it actually owns.
6. **Keep changes incremental.** Refactor one coherent area at a time and preserve observable behavior.
7. **Avoid unrelated cleanup.** Every change should be traceable to a finding in this specification.

## 3. Workstream A — Oversized and multi-responsibility types

Review the following types. For each, document the current responsibilities, dependencies, and likely cohesion boundaries before changing code.

### A1. Core content validation

**Target:** `NullByte.Core/Content/ContentValidation.cs`

The validation implementation is a large central collection of checks covering setup and network structure, balance, narrative and discoveries, dialogue, activities, companies and factions, hardware and augmentations, programs and unlocks, event rules, and cross-content references.

Investigate extracting cohesive validation groups, potentially including:

- Setup and network validation.
- Balance validation.
- Narrative and dialogue validation.
- Progression and unlock validation.
- Activity and organization content validation.
- Event-rule validation.

Keep a clear public validation entry point and shared diagnostic model. Do not create one validator per DTO/content type merely to reduce file size. Avoid duplicating cross-reference logic or fragmenting validation order and diagnostic ownership.

**Acceptance criteria**
- Each validator has a coherent, documented responsibility.
- The entry point preserves the current validation API and diagnostic behavior unless an intentional API change is justified.
- Existing error codes, severity, source paths, definition IDs, JSON paths, and deterministic ordering remain stable.
- Tests cover both individual validation groups and aggregate validation.

### A2. Presentation content loading

**Target:** `NullByte.Presentation/Content/ContentLoader.cs`

The loader currently combines content-pack file access, manifest processing, deserialization, mapping to Core records, event-rule mapping, path validation, and error/source translation.

Investigate separating the distinct stages while keeping `ContentLoader` as the orchestration boundary. Possible collaborators include:

- Manifest/content-pack reader.
- Strict JSON document deserializer.
- DTO-to-Core mapper.
- Source/diagnostic location resolver.

Do not create a class for every DTO or content type. Keep file-system concerns in Presentation and gameplay validation in Core.

**Acceptance criteria**
- Loading from a directory and loading from in-memory documents continue to use the same mapping and validation path.
- Strict JSON behavior and manifest-relative path safety are preserved.
- Runtime load failures retain their structured source information.
- Content editor validation remains consistent with runtime loading.

### A3. Enhanced editor workspace

**Target:** `EditorWorkspaceViewModel.cs` in the Enhanced presentation

The workspace currently coordinates document navigation and persistence, script execution lifecycle, RAM/process monitoring, runtime replacement, file-system events, language completion, diagnostics, output, and UI state.

Review whether the following are genuinely independent responsibilities:

- Document/workspace state and persistence.
- Script execution lifecycle and runtime notifications.
- Runtime/process monitoring.
- Language services and completion.
- Diagnostics and output presentation.

Extract only collaborators with clear ownership and meaningful interfaces. The workspace may remain the composition point for these features. Do not turn every command or property into a service.

**Acceptance criteria**
- The workspace's public UI behavior and command bindings remain stable.
- Runtime subscriptions and disposal have explicit ownership.
- No new polling or duplicate state is introduced.
- Unit tests cover extracted behavior and workspace coordination.

### A4. Script runtime

**Target:** `NullByte.Scripting/ScriptRuntime.cs`

The runtime coordinates process execution, cancellation, RAM/process integration, suspend/kill behavior, restart attempts, prestige/new-session cleanup, notifications, and output.

Review the division between runtime coordination, process execution/management, and restart coordination. Keep a single clear owner for lifecycle sequencing and cancellation. Avoid duplicating authoritative process state already owned by Core.

**Acceptance criteria**
- Process lifecycle, cancellation, suspend, restart, and session replacement semantics remain unchanged.
- Core remains authoritative for persisted game process state.
- Runtime notification ordering and listener-failure isolation remain intact.
- Tests cover cancellation races, restart cancellation, and disposal.

### A5. Content editor workspace

**Target:** `NullByte.Presentation/ContentEditor/Framework/ContentEditorWorkspaceViewModel.cs`

The workspace currently coordinates navigation, document editing, diagnostics, JSON editing, content CRUD, publishing, and dirty state.

Review whether document coordination, editing operations, diagnostics/navigation, and publishing coordination have distinct ownership. Preserve the shared lossless document model used by structured and JSON editing.

**Acceptance criteria**
- Structured and JSON editing continue to operate on the same backing documents.
- Dirty tracking, diagnostics, selection navigation, and publishing behavior remain consistent.
- The document foundation remains independent of WPF and Nodify.
- Extracted components have cohesive responsibilities rather than merely mirroring UI tabs.

## 4. Workstream B — Semantic clarity and overloaded concepts

### B1. Chronicle and progression state

**Target:** `NullByte.Core/Gameplay/Chronicle/ChronicleState.cs`

The current state includes completed event rules, permanent/run unlocks, narrative entries, discoveries, pending dialogue scenes, completed dialogue entries, and committed dialogue paths.

The term *Chronicle* suggests a historical record, while some owned data represents current progression capabilities or pending dialogue execution.

Investigate whether the aggregate is still cohesive and whether a clearer internal grouping or split is warranted. Candidate conceptual groups include:

- Progression capabilities and completed rules.
- Narrative history and discoveries.
- Dialogue progress and pending scenes.

A possible `ProgressionState` or similar concept is only a design option, not a predetermined solution. First map persistence, prestige carry, reset behavior, projections, and all consumers. Do not split state if doing so creates more coordination and coupling than it removes.

**Acceptance criteria**
- A written responsibility map and proposed state model exist before implementation.
- Save/load compatibility and prestige carry semantics are explicitly addressed.
- No progression facts are lost, duplicated, or given competing owners.
- Tests cover fresh run, save/restore, and prestige behavior.

### B2. Activities and Operations

The current distinction is meaningful:

- **Activities** represent player work or background pursuits such as study, training, and crime.
- **Operations** represent server/game actions such as hack, grow, weaken, backdoor, and sleep.

Preserve this distinction unless code inspection reveals concrete overlap. Review helper names such as `ActivityOperations.cs`, which may imply that the type handles operations when it actually coordinates activity lifecycle.

Consider a more accurate name such as `ActivityLifecycle` or `ActivityCommands`, selected only after inspecting its actual responsibility.

**Acceptance criteria**
- Activity and operation vocabulary remains distinct and consistently applied.
- Renames improve semantic accuracy without changing behavior.
- No new umbrella abstraction is introduced solely to unify unrelated workflows.

### B3. Lifetime terminology

**Target:** `NullByte.Core/Gameplay/Lifetime.cs`

The current term describes whether progression facts survive a run or persist permanently. Review whether *Lifetime* is sufficiently precise in call sites and authored/runtime concepts.

Consider alternatives such as `ProgressionScope` or `PersistenceScope` only if they communicate the meaning more clearly. Check for collisions with .NET lifetime terminology and dependency/service lifetimes.

**Acceptance criteria**
- The chosen term is unambiguous in gameplay and persistence contexts.
- All related identifiers and documentation use the same vocabulary.
- Serialized content/save formats are not changed without an explicit compatibility plan.

### B4. Event rules

The event, condition, and effect catalogues and the matching/execution pipeline provide shared metadata to validation, runtime, and the content editor.

The architecture appears justified. Review terminology and boundaries, but do not replace it with a generic rules engine or duplicate catalogue metadata across consumers without evidence of a concrete problem.

**Acceptance criteria**
- Catalogue metadata remains a single source of truth for validation, runtime, and editor metadata.
- Event matching and effect execution remain loop-owned.
- Any renaming is supported by a clear reduction in ambiguity.

## 5. Workstream C — Source organization

### C1. Presentation interface folder naming

**Target:** `NullByte.Presentation/Interfaces/`

The folder contains user-facing presentation implementations rather than C# interface contracts. Consider renaming it to `Presentations/`, with `Classic/` and `Enhanced/` beneath it, or another name that clearly denotes presentation compositions.

Prefer `Presentations` if it fits the existing namespace and resource conventions. Preserve the current separation between the two presentation implementations and their shared services.

**Acceptance criteria**
- Folder and namespace names describe user-facing presentation compositions.
- Resource lookup, XAML build actions, and namespaces are updated consistently.
- Shared services remain outside the individual presentation implementations where appropriate.

### C2. Core organization

Review the Core root and `Gameplay` organization for concepts that do not clearly belong where they currently live. In particular, inspect cross-feature concepts such as:

- `BalanceConfig`
- `GameMode`
- `GameSetup`
- `HackingFormulas`
- `Lifetime`
- `DeterministicRandom`

Also review whether `Gameplay/Requirements`, currently a very small area, represents a genuinely shared gameplay concept or whether its contents belong nearer their consumers.

Do not create folders merely to reduce the number of files in a directory. Keep feature ownership visible and avoid moving types across project boundaries without a concrete reason.

**Acceptance criteria**
- Root-level and cross-feature types have an intentional, documented home.
- Feature-specific types remain grouped with their owning feature.
- No additional project is introduced.
- Namespace changes are consistent and do not create compatibility shims without need.

### C3. Test organization

Review `NullByte.Core.Tests`, where many test files are currently located at the project root, and compare it with the more feature-oriented Presentation test layout.

Organize Core tests by the production feature or cohesive concern they exercise. Identify large files that combine multiple independent subjects (including files such as `FactionAugmentationTests.cs` and `GeneralizedSkillsAndActivitiesTests.cs`) and split them only when doing so improves discoverability and test ownership.

**Acceptance criteria**
- Test folders mirror production feature ownership where practical.
- Test names continue to follow `MethodName_StateUnderTest_ExpectedBehavior`.
- Shared fixtures/builders remain in the test project's `Infrastructure/` folder; one-off setup stays local.
- Test behavior and coverage are unchanged.

### C4. Multiple types per file

Apply the existing convention consistently: one primary type per file is the default, with small, closely related records/enums permitted to share a file.

Review small immutable event/effect definition types and similar declarations for opportunities to group tightly related types. Do not split or combine files mechanically. Keep substantial behavior in files that are easy to locate by type name.

**Acceptance criteria**
- File organization reflects cohesion and discoverability.
- Exceptions to one-primary-type-per-file are deliberate and locally understandable.
- No file moves are made solely to satisfy a numerical rule.

## 6. Workstream D — Abstraction density review

Across the codebase, identify abstractions that add indirection without providing meaningful value.

For each candidate, ask:

- Does it represent a stable concept or contract?
- Does it have multiple meaningful implementations or consumers?
- Does it enforce ownership, dependency direction, or lifecycle?
- Does it isolate a real external dependency or volatile implementation?
- Would removing it make the code easier to understand without increasing coupling?

Prioritize wrappers, one-use interfaces, pass-through services, duplicate models, and layers that merely forward calls. Retain abstractions that protect meaningful boundaries, including typed commands/queries, immutable views/snapshots, feature registration, event/condition/effect catalogues, ScriptApi separation, and the lossless content document model.

**Acceptance criteria**
- Each removed abstraction has a documented reason.
- Dependency direction and testability are not weakened.
- No broad abstraction framework is introduced as a side effect of the review.

## 7. File size and responsibility guidelines

Use file size as a prompt for investigation, not as a hard limit:

- Around 500 lines: review responsibility and cohesion.
- Around 1,000 lines: require an explicit explanation if the type remains consolidated.
- Smaller files may still be poorly designed; larger files may be cohesive.

A refactor is justified when it improves at least one of:
- Single, understandable responsibility.
- Cohesion and locality of related behavior.
- Clear ownership of mutable state and lifecycle.
- Reduced semantic ambiguity.
- Easier testing without excessive mocking or indirection.
- Easier navigation and discoverability.

## 8. Implementation sequence

Implement this specification in focused stages:

1. **Inventory and confirm findings.** Recheck the current code, line counts, consumers, and existing tests. Record which findings remain valid and identify dependencies between them.
2. **Low-risk organization.** Apply justified file/folder/namespace and test organization changes. Keep behavior unchanged.
3. **Focused responsibility refactors.** Refactor content validation, content loading, editor workspaces, and script runtime in separate changes. Do not combine unrelated large-class refactors into one commit.
4. **Semantic design decisions.** Resolve Chronicle/progression state and terminology changes through explicit designs before implementation.
5. **Abstraction review.** Remove only proven unnecessary indirection after the responsibility boundaries are clear.

Each stage should be independently reviewable and revertible. Update the relevant living documentation when architecture or conventions change.

## 9. Constraints

- Preserve the existing four-project architecture and dependency direction: Core owns game state and gameplay rules; Presentation owns WPF and content/file adapters; Scripting owns runtime implementation; ScriptApi owns script-facing contracts.
- Do not reintroduce the removed Domain or Infrastructure projects.
- Core remains free of WPF, file I/O, and Roslyn.
- Preserve the single-owner game loop, typed command/query boundary, immutable published views, and snapshot ownership.
- Do not move content loading or file-system responsibilities into Core.
- Do not duplicate authoritative state between Core and Presentation/Scripting.
- Do not launch the WPF application for visual inspection without explicit user approval.
- Do not edit generated wiki output manually.
- Keep changes scoped; update tests and living documentation alongside implementation.
- Never commit directly to `master`; use a focused feature branch and obtain approval before merging.

## 10. Verification

For each implementation stage:

- Run the owning test project first.
- Run the full solution tests when practical.
- Run `dotnet format NullByte.slnx --verify-no-changes --severity warn`.
- Run the Release build and CI.
- Review public API, serialized content, save compatibility, runtime lifecycle, and disposal implications.
- Confirm that no behavior changes were introduced unless explicitly part of an approved design.

## 11. Completion criteria

This specification is complete when:

- Every target in Workstreams A–D has been reviewed and has an explicit keep/refactor/rename decision.
- Justified refactors have clear responsibility boundaries and focused tests.
- Semantic terms are consistent across code, authored content, and documentation.
- Folder and namespace organization makes feature ownership easier to understand.
- Unnecessary abstractions have been removed without weakening real architectural boundaries.
- Living architecture/development documentation reflects the resulting code.
- The solution builds, formatting verification passes, and CI is green.

## 12. Out of scope

- Rewriting the game architecture or introducing new projects.
- Replacing the command/query model, immutable views, feature registration, or event-rule catalogues.
- Reworking gameplay behavior or authored content unrelated to the findings.
- Mechanical splitting of every large file or enforcing arbitrary line-count limits.
- A broad naming or formatting sweep without demonstrated improvement.
