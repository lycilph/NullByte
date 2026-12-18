# Code Completion and Shared Language Services — Specification

**Status:** Phases 1, 2 and 3 complete. Phase 4 is not started and depends on the external editor host/protocol.  
**Implementation branch:** `feature/editor-code-completion`  
**Last reviewed:** 2026-12-16

This is a living specification. Update its phase status, decisions, implementation notes and acceptance evidence as work progresses. Do not leave completed phases marked in progress, and record scope changes here before or alongside implementing them.

Related documents: `EDITOR_SPECIFICATION.md` (historical built-in editor design), `ARCHITECTURE.md`, `CODEBASE.md`, `DEVELOPMENT.md`, and `ROADMAP.md`.

## 1. Purpose

Add C# code completion to the built-in AvalonEdit editor while establishing reusable language-service infrastructure for a future external editor integration.

The language intelligence must be independent of the editor UI and transport. AvalonEdit is one client; a future external editor host is another. Both must consume the same language-service contract and receive equivalent results for the same source snapshot and compilation context.

## 2. Goals

1. Provide useful C# completion in the built-in editor.
2. Reuse Roslyn and the current NullByte scripting compilation rules.
3. Keep Roslyn and editor-specific types out of the shared request/response contract.
4. Support unsaved source buffers and multi-document editing.
5. Resolve `#include` dependencies against a consistent snapshot from the document's origin server.
6. Make requests asynchronous, cancellable and safe against stale responses.
7. Design the contract so an external editor can call it without referencing WPF, AvalonEdit or Roslyn.
8. Leave a documented path to hover, signature help and go-to-definition.

## 3. Non-goals for the initial delivery

- Implementing an external editor client or transport.
- Replacing AvalonEdit.
- Adding a new scripting language.
- Debugging, execution or changes to script security policy.
- Automatically accepting or rewriting code beyond the selected completion item's defined insertion.
- Delivering hover, signature help or go-to-definition in the initial completion phase (the contract should accommodate them).

## 4. Architectural design

### 4.1 Responsibilities

**Shared contracts (Core scripting boundary)**

Define editor-neutral request and response types. Requests identify the document, source text, caret offset and the include/source context needed to reproduce the compilation environment. Responses contain plain data suitable for both in-process presentation and later serialization.

The contract must not expose Roslyn objects, WPF types, AvalonEdit types, workspace objects or transport-specific types.

**Roslyn implementation (NullByte.Scripting)**

Implement language intelligence using the same effective C# environment as script compilation: language version, metadata references, default imports/usings, generated script wrapper, ScriptApi surface, include semantics and applicable source mapping.

Refactor shared compilation-environment construction rather than maintaining a second, subtly different set of references or wrapper rules. Completion must not execute or emit player code.

**Builtin editor adapter (NullByte.Presentation)**

Translate AvalonEdit document/caret events into language-service requests, display results through AvalonEdit's completion UI, and apply the chosen neutral completion item. It owns popup presentation and editor interaction, not C# semantics.

**Future external editor adapter**

Translate the external editor's document state into the same request contract and map neutral results to that editor's UI/protocol. The language service must not read the game VFS itself or depend on a particular transport.

### 4.2 Shared contracts

Implemented names and shapes in `NullByte.Core.Scripting`:

- `IScriptLanguageService`: asynchronous completion, Quick Info, signature-help and definition entry points without exposing Roslyn or editor dependencies.
- `ScriptLanguageRequest`: document identity, virtual file name, current source text, caret offset, document version, included-file snapshot and trigger kind/character (invoke or insertion).
- `ScriptSourceFile`: one immutable virtual path/source pair from the document's origin-server snapshot.
- `ScriptCompletionResult`: echoes document identity, version and caret offset for stale-response rejection.
- `ScriptCompletionItem`: display text, kind, sort text, neutral text changes (primary replacement first), resulting caret offset, commit-character behavior, optional detail/documentation and optional RAM-cost metadata.
- `ScriptTextChange`: replacement range and new text expressed in offsets in the player's primary source buffer.

The request carries the included files as an immutable snapshot list rather than a live source-provider callback. This is intentionally transport-neutral: the game-facing adapter must capture the required files through the game-thread/query boundary before invoking Roslyn; an external adapter can send the same snapshot over its protocol. The service itself never reads the VFS.

The request must carry enough context to avoid relying on whichever editor tab or server happens to be active when the request is processed. Include resolution is based on the document's origin server and a consistent snapshot. The service must not reach into the game runtime or VFS from a background Roslyn operation.

The contract accepts cancellation tokens. Completion results echo document/version/caret correlation; semantic results are computed only from the supplied immutable request snapshot. Clients discard results for stale state.

### 4.3 Compilation environment parity

Completion must reflect what the game can compile and what its security rules permit. Reuse the current compiler's language version, references, default usings, wrapper and include model. Avoid suggestions that are knowingly unavailable or prohibited by the actual script environment.

Syntax errors and incomplete source are normal while editing; completion should still provide useful results where Roslyn can recover a syntax/semantic context. Do not run the full emit/security/RAM pipeline on every keystroke. Reuse the relevant parse/compilation inputs and semantic model work without executing scripts.

### 4.4 Lifetime and performance

- Reuse stable metadata references and Roslyn composition/workspace infrastructure where appropriate.
- Avoid rebuilding the full workspace/project from scratch for every keystroke.
- Keep document/project state isolated across tabs and source snapshots.
- Support cancellation of superseded requests.
- Debounce automatic completion modestly; explicit invocation should not wait for the automatic debounce.
- Reject stale responses when the document version, caret position or active document no longer matches.
- Warm up expensive one-time language-service initialization asynchronously; startup must not block on it.
- Measure responsiveness with representative scripts and includes before tuning caching complexity.

The exact Roslyn workspace strategy is an implementation decision to validate against the current package versions and compilation model. Do not assume a particular legacy implementation can be copied unchanged.

## 5. Initial editor behaviour

| Interaction | Expected behaviour |
|---|---|
| Type `.` | Request automatic member completion |
| Continue typing | Filter the current completion list |
| Ctrl+Space | Explicitly request completion |
| Enter / Tab | Accept the selected item according to AvalonEdit conventions |
| Escape | Dismiss the popup |
| Move caret or switch document | Dismiss or refresh; never apply stale results |
| No useful results | Do not leave an empty/stale popup open |

Completion must work on unsaved buffers. It must not save the document, change its dirty state, or run the script.

Acceptance/insertion behaviour must be tested for replacement spans, existing text after the caret, punctuation/commit characters, and caret placement after insertion. Do not assume that inserting only the display label is correct for every completion kind.

## 6. Implementation phases and status

Each phase must update this section as work progresses. A phase is complete only when its deliverables, tests and relevant documentation updates are complete and reviewed. Run the full validation commands required by `DEVELOPMENT.md` at the agreed integration points; do not use `[skip ci]`.

### Phase 0 — Specification and baseline

**Status: Complete (2026-12-16).**

- [x] Record the approved architecture and four-phase delivery plan in this living specification.
- [x] Add this specification to the README's current specifications index.
- [x] Create the feature branch `feature/editor-code-completion` from `master`.
- [x] Record the legacy implementation as a reference, not as code to copy wholesale.
- [x] Verify the current compiler and legacy language-service details against source; record required adaptations below.

### Phase 1 — Shared language-service infrastructure

**Status: Complete. Full CI passed on 2026-12-16.**

Deliverables:

- [x] Define neutral Core contracts and DTOs for completion, including source/document identity, caret offset, version/correlation, trigger kind/character, commit behavior and include snapshot context.
- [x] Refactor compiler-environment construction so compilation and language intelligence share the same parse options, references, imports/usings, wrapper and include semantics.
- [x] Implement the Roslyn-backed language service in `NullByte.Scripting`.
- [x] Add matching Roslyn Workspaces/Features dependencies at compatible versions only where required by the chosen implementation.
- [x] Support incomplete source and unsaved buffers without emitting or executing code.
- [x] Add unit tests for ScriptApi completion, included-file completion, incomplete syntax, insertion trigger, cancellation and editor request/snapshot wiring. Full CI passed.
- [x] Document service registration/lifetime and architecture boundaries in `ARCHITECTURE.md` and `CODEBASE.md`.

Exit criteria:

- The language service can be exercised in tests without WPF or AvalonEdit.
- Equivalent requests produce equivalent results regardless of which editor client submits them.
- No editor-specific or Roslyn-specific types leak through the shared contract.
- Full build, tests, formatting and architecture checks pass.

### Phase 2 — Built-in AvalonEdit integration

**Status: Complete. Automated validation and manual WPF play-test passed.**

Deliverables:

- [x] Add a Presentation adapter that maps AvalonEdit document/caret state to the shared contract.
- [x] Display completion results using AvalonEdit's `CompletionWindow` and `ICompletionData`.
- [x] Implement automatic completion after `.` and explicit Ctrl+Space.
- [x] Implement filtering, selection, Enter/Tab acceptance, punctuation commit, dismissal and source-buffer text edits with caret restoration.
- [x] Handle multiple tabs, unsaved buffers, document switches, edits during requests and stale document/version/caret/session responses.
- [x] Keep completion presentation/theme consistent with the built-in editor after manual visual review.
- [x] Complete manual verification in the running WPF application; automated view-model request/snapshot wiring coverage is green.
- [x] Keep current implementation details in `ARCHITECTURE.md` and `CODEBASE.md`; `EDITOR_SPECIFICATION.md` remains a historical design record.

Exit criteria:

- Completion works in the built-in editor for the current script API and normal C# language constructs.
- No stale popup can overwrite a newer document/caret state.
- Completion does not save or execute the document.
- Full validation and manual acceptance checks pass.

### Phase 3 — Additional language features

**Status: Complete. Full CI and manual WPF play-test passed (2026-12-16).**

Deliverables:

- [x] Add editor-neutral contracts for Quick Info, signature help and source-definition locations.
- [x] Implement hover / Quick Info using Roslyn symbol information, XML documentation and RAM-cost metadata.
- [x] Implement signature help for method and constructor calls, including overload selection, active parameter and parameter documentation.
- [x] Implement go to definition for the active script and included source files, mapping generated wrapper locations to original source locations.
- [x] Expose snapshot-based operations through the editor workspace view model, preserving origin-server include snapshots.
- [x] Add built-in editor interactions: mouse-hover Quick Info, signature help after `(` and `,`, and F12 navigation.
- [x] Add service tests for API Quick Info, method signature help and included-file definition lookup.
- [x] Run full formatting, build, test and architecture validation successfully (push run 5541 and PR run 5542; 1,212 tests passed, 0 failed).
- [x] Complete manual WPF play-test for hover, overload/parameter updates, same-file navigation and included-file navigation.

Exit criteria:

- Each delivered feature works through the shared service and the built-in adapter.
- Unsupported or unresolved locations fail gracefully.
- Tests and full validation pass.
- Manual WPF acceptance confirms the interaction and presentation.

### Phase 4 — External editor integration

**Status: Not started; depends on the external editor host/protocol being ready.**

Deliverables:

- [ ] Identify the external editor host's document lifecycle and request/response protocol.
- [ ] Define transport mapping for the existing neutral contract; do not place transport concerns in Core or the Roslyn service.
- [ ] Supply unsaved document text, document version and consistent origin-server include snapshots.
- [ ] Implement the external editor adapter for all language-service operations available in the shared contract: completion, Quick Info, signature help and go-to-definition.
- [ ] Add protocol/host integration tests and verify parity with the built-in editor for equivalent source snapshots, including unsaved buffers and included-file definitions.
- [ ] Update the external editor documentation and this specification with the actual protocol and limitations.

Exit criteria:

- The external editor uses the same language-service implementation as the built-in editor for completion, Quick Info, signature help and definition lookup.
- Unsaved buffers and include snapshots behave consistently, including navigation into included files.
- The editor-specific UI and transport adapter are the only layers that differ.
- Integration tests and full validation pass.

## 7. Testing strategy

Tests should follow repository conventions: `MethodName_StateUnderTest_ExpectedBehavior`, project-local `Infrastructure/`, deterministic fakes, and `TestContext.Current.CancellationToken` for cancellation-token tests.

Cover at least:

- Known ScriptApi members and ordinary C# symbols are suggested.
- Suggestions are consistent with the compiler's references, imports and wrapper context.
- Forbidden/unavailable APIs are not presented as valid NullByte script capabilities where the semantic/security model can determine that.
- Incomplete expressions and syntax errors do not crash completion.
- Included types/members are visible when the include snapshot resolves.
- Missing/invalid includes fail gracefully and do not read another server's files.
- Unsaved source is used; no VFS write or script execution occurs.
- Cancellation and out-of-order completion requests cannot surface stale results.
- Different documents/tabs do not share source accidentally.
- Completion insertion replaces the intended text and leaves the caret correctly positioned.
- Quick Info, signature help and definition lookup return useful results for API members, overloads and included-source declarations.
- Definition lookup returns a root-script location or a virtual included-file path, and unresolved/framework-only symbols return no location.
- External adapter parity can later be tested using the same request fixture and expected neutral response.

## 8. Implementation log and decisions

Append dated notes here when a phase changes status, a material design decision is made, or an implementation constraint changes the plan. Keep this concise; detailed current architecture belongs in `ARCHITECTURE.md`.

### 2026-12-16 — Approval and initial baseline

- User approved the shared Roslyn language-service approach and requested that the phases be documented and maintained during implementation.
- The built-in editor uses AvalonEdit 6.3.1.120.
- Current `NullByte.Scripting` references `Microsoft.CodeAnalysis.CSharp` 5.12.0; the preserved legacy project used `Microsoft.CodeAnalysis.CSharp.Features` 5.12.0, which is the first package to evaluate for current completion APIs.
- The preserved `Version0_8` branch contains a `ScriptLanguageService` reference implementation covering completion, Quick Info, signature help, definition, XML documentation, RAM metadata and warm-up. It depends on compiler helpers and include types that have since changed; port behaviour, not implementation wholesale.
- Current compilation constructs its Roslyn references and generated wrapper inside `ScriptCompiler`. The current include resolver accepts an async reader, so the new language-service request will adapt its immutable included-file list to that resolver rather than read the VFS.
- Current `ScriptService` already demonstrates the required boundary: query source files before dispatching Roslyn compilation to the thread pool. The language-service caller must similarly provide a captured source snapshot.

### 2026-12-16 — Core contract added

- Added `NullByte.Core/Scripting/IScriptLanguageService.cs` with editor-neutral request/result/item DTOs and a completion interface.
- Requests carry a document ID, virtual filename, unsaved source text, caret offset, monotonically increasing document version and included-file snapshot.
- Results echo document ID/version/caret offset. Completion edits are represented as source-buffer text changes, not Roslyn `TextChange` objects.
- This is the first Phase 1 deliverable. No Roslyn implementation or editor integration has been added yet.


### 2026-12-16 — Phase 1 implementation

- Extracted `ScriptCompilationEnvironment` from `ScriptCompiler`; both compilation and completion now use the same parse options, references and compilation options.
- Extracted `ScriptSourceGenerator` and switched the compiler to use it. It emits the player wrapper and maps source spans/positions back to the original buffer.
- Added the Roslyn-backed `ScriptLanguageService` using an `AdhocWorkspace`, a shared project and the `Microsoft.CodeAnalysis.CSharp.Features` 5.12.0 package. Each request uses its own immutable solution snapshot with included files as additional documents.
- Added completion request correlation, trigger kind/character and commit-character metadata. The first neutral text change is the primary replacement; remaining changes are additional source edits.
- Registered the service in Presentation and added asynchronous warm-up after the shell is shown.
- Added tests for `nb.` API members, a member from an included source file, and incomplete member access. The initial CI run passed formatting, build and tests before the trigger/commit DTO refinement; the latest revision is being revalidated.
- Updated `ARCHITECTURE.md` and `CODEBASE.md` to describe the shared service boundary and current implementation.


### 2026-12-16 — Phase 2 implementation

- Added `IScriptSourceSnapshotProvider` to Core and `ScriptSourceSnapshotProvider` to Scripting. It resolves recursive includes through typed game queries and prefers open same-server editor buffers over disk contents.
- Added stable language-document identity and source version tracking to editor documents. Path changes also increment the version because they change include resolution context.
- Added `EditorWorkspaceViewModel.GetCompletionsAsync`, which captures the active buffer, version, path and same-origin open buffers before awaiting source capture and Roslyn.
- Added AvalonEdit integration in `EditorSurfaceView`: automatic completion after `.`, Ctrl+Space, popup filtering, Enter/Tab acceptance, punctuation commit, Escape dismissal, and application of neutral text edits.
- Added cancellation for superseded requests and checks for active document, source version, caret, and game-session identity before showing results.
- Added a view-model test verifying that completion uses the origin server and unsaved contents of other open include buffers.
- Follow-up UI refinement: explicitly theme the completion popup and its list items from the editor palette, refresh the styling on theme changes, disable horizontal scrolling, and allow the popup to size to its content up to a maximum width.
- Automated build/test validation and manual WPF play-test passed. The popup was verified in the dark theme, including filtering, acceptance, include snapshots, multi-tab behavior and stale-request handling.


- **CI update:** Full GitHub Actions validation passed on the Phase 2 implementation commit (run 5483, 2026-12-16). Formatting, build and test stages are green. No merge to `master` has been made.


### 2026-12-16 — Phase 2 validation complete

- User completed the WPF play-test successfully, including the previously listed completion, include-file, multi-tab, cancellation and popup interaction scenarios.
- Follow-up popup refinement applies the editor palette to the completion window and list items, refreshes styling on theme changes, disables horizontal scrolling and sizes the popup to its content with a maximum width.
- GitHub Actions push run 5493 and pull-request run 5494 both passed formatting, build and tests.
- Phase 2 is complete. No changes have been merged to `master`.


### 2026-12-16 — Phase 3 implementation started

- Extended the Core language-service contract with neutral Quick Info, signature-help and definition result DTOs.
- Added Roslyn implementations using QuickInfoService, symbol lookup, XML documentation and source locations. Included-file definition results retain their virtual path; root-script locations map through the generated wrapper's line directives.
- Exposed the new operations through EditorWorkspaceViewModel using the same origin-server include snapshot strategy as completion.
- Added built-in editor interactions: mouse-hover Quick Info, signature help after opening a call or typing an argument separator, and F12 go-to-definition. Definition navigation opens included files against the originating server.
- Added service tests for API Quick Info, method signature help and included-file definition lookup. CI and WPF acceptance are pending; Phase 3 remains in progress.


### 2026-12-16 — Phase 3 validation complete

- User confirmed that all Phase 3 WPF scenarios work as expected: Quick Info on hover, signature help with active-parameter updates, F12 navigation within the current script, and navigation to declarations in included files.
- GitHub Actions push run 5541 and pull-request run 5542 both passed formatting, build, architecture checks and all 1,212 tests (0 failures).
- Marked Phase 3 complete. Phase 4 remains deferred until the external editor host/protocol is ready. PR #271 remains open; no merge to `master` has been made.
