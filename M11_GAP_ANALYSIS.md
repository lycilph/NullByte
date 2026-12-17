# M11 — VS Code Feature Parity and Gap Analysis

**Status:** Agreed scope; implementation pending  
**Milestone:** M11 — External integrations  
**Implementation branch:** `feature/m11-external-integrations`  
**Last reviewed:** 2026-12-17

## 1. Purpose

This document records the agreed feature-gap assessment between the rewritten VS Code extension and the legacy `Version0_8` extension. It is a living scope and progress checklist for the remaining M11 work. Update it when requirements change, work is implemented, or a deliberate deferral is made.

The legacy extension is a behavioural and UX reference only. Its implementation, dependencies and protocol are not to be carried forward. New features must use the M11 protocol and the current Core/Scripting application boundaries.

This document supplements `M11_SPECIFICATION.md`; it does not replace the protocol, security, architecture or lifecycle requirements defined there.

## 2. Current baseline

The rewritten extension already provides:

- Local discovery, authenticated loopback connection, protocol negotiation and reconnect after integration start/stop/restart.
- Automatic opening of a shared `NullByte` workspace with discovered servers shown by hostname.
- Virtual filesystem browsing and file read/write with optimistic-concurrency protection.
- Game-pushed file-change and workspace-reset notifications.
- C# language mode for `.cx` files.
- Completion, hover, signature help and go-to-definition.
- Debounced compiler/analyzer/include diagnostics in the VS Code Problems panel, with source mapping and stale-result protection.
- Output-channel logging and connection status feedback.

The protocol currently documents file listing, reading and writing, but the virtual filesystem does not yet expose the full set of legacy file operations. Script execution and RAM-cost tooling are also not yet exposed.

## 3. Agreed remaining scope

### A. Complete virtual filesystem operations

**Decision: Include all game filesystem operations supported by the game.**

In addition to the existing list/read/write support, the extension should expose:

- [ ] Create directory.
- [ ] Delete file.
- [ ] Delete directory, using the game's supported recursive/non-recursive semantics.
- [ ] Rename or move file.
- [ ] Rename or move directory.

Implementation requirements:

- Operations must be implemented through documented M11 protocol methods and Core application use cases; the extension must not manipulate host paths or bypass game rules.
- Validate paths and operation permissions on the application side.
- Preserve server identity and virtual-path semantics across multi-server workspaces.
- Handle name collisions, missing paths, non-empty directories and other domain errors with actionable VS Code errors.
- Emit the appropriate file-change notifications so Explorer state and open documents remain consistent.
- Define safe behavior for open/dirty documents affected by delete or rename.
- Add protocol, application and extension tests for success, failure, path validation and notifications.

### B. RAM-cost analysis in VS Code

**Decision: Add the legacy RAM-cost improvements to the rewritten extension.**

- [ ] Add a command to calculate/display the RAM cost of the current script.
- [ ] Add an editor CodeLens affordance for RAM-cost analysis.
- [ ] Use the game's existing compiler/RAM-analysis service and report its errors; do not duplicate compilation or RAM calculation in TypeScript.
- [ ] Ensure analysis uses the current editor buffer, including unsaved edits, and follows the same include-resolution behavior as diagnostics.
- [ ] Present the result and failures clearly, without treating RAM analysis as script execution.

### C. Script execution commands

**Decision: Add two distinct run commands, because most scripts do not require arguments.**

- [ ] **Run** — run the current script with no arguments.
- [ ] **Run with Arguments** — prompt for arguments, then run the current script with those arguments.
- [ ] Add a convenient editor CodeLens/run affordance where appropriate, without making the argument prompt mandatory for the simple Run command.
- [ ] Save the current document before either command executes. If saving fails or a concurrency conflict exists, do not run stale content.
- [ ] Submit execution to the game's process lifecycle through the M11 protocol. The extension must not compile or execute scripts locally.
- [ ] Return and surface process identity, startup/compilation failures and other structured errors.
- [ ] Preserve the existing process ownership rules: disconnecting or stopping the integration must not terminate an already-launched game process.
- [ ] Cover empty arguments, quoted/space-containing arguments, invalid scripts, save conflicts, process creation and disconnect behavior with tests.

The simple Run command must never show an argument prompt; it supplies an empty argument list. Run with Arguments is the explicit opt-in path for scripts that need input.

### D. Language mode and grammar

**Decision: Keep the current approach for now.**

The extension will continue assigning `.cx` documents to VS Code's built-in `csharp` language mode. A dedicated NullByte language ID, TextMate grammar and custom language configuration are not part of the current M11 scope.

Revisit this only if testing reveals concrete limitations that cannot be addressed through the C# language mode and existing language providers.

### E. Connection discovery configuration

**Decision: Keep the current discovery-file approach.**

The extension will continue reading the game-managed local discovery document. A user-configurable connection-file location or manually configured endpoint is not required for the current release. The loopback-only boundary and per-start credential remain authoritative.

Revisit only if a real deployment or development scenario demonstrates that the managed discovery location is insufficient.

## 4. Quality and coverage improvements

The following improvements are also agreed and should be included as part of completing the feature set:

- [ ] Expand standalone extension tests beyond protocol/discovery to cover virtual filesystem path mapping, multi-server behavior, file notifications, document refresh, language-provider mapping, diagnostics aggregation/version handling, and command argument handling.
- [ ] Add end-to-end coverage for the newly added file operations, RAM-cost requests and script execution workflows.
- [ ] Complete lifecycle/security acceptance coverage: start/stop/restart while playing, fresh credentials, reconnect, stale discovery cleanup, malformed requests, authentication failure, disconnect during a request, and preservation of already-running scripts.
- [ ] Verify protocol compatibility and capability negotiation for every newly added method.
- [ ] Update setup documentation and the codebase/roadmap maps as implementation evolves.
- [ ] Review the extension against the legacy workflows after implementation, recording any remaining intentional differences here.

Diagnostics are already implemented in the new extension. Their remaining work is validation and broader regression coverage, not a second diagnostics implementation. In particular, verify that diagnostic severities and source mapping remain sufficient for the game language service.

## 5. Suggested implementation order

1. Complete protocol and Core application contracts for directory creation, deletion and rename/move; implement the VS Code filesystem operations and notification behavior.
2. Expose RAM-cost analysis through the protocol, then add the command and CodeLens.
3. Expose game-owned script execution, then add the no-argument Run and prompted Run with Arguments commands.
4. Add focused extension tests and end-to-end acceptance tests for the new workflows.
5. Perform a final legacy-workflow comparison, update documentation and close the M11 acceptance checklist.

This order may be adjusted where shared protocol or application work makes another sequence more efficient, but the agreed scope in §3 should not be silently dropped.

## 6. Scope decisions at a glance

| Area | Decision |
| --- | --- |
| File operations | Full supported game filesystem operation set, not just list/read/write |
| RAM-cost | Add command and CodeLens |
| Script execution | Add separate Run and Run with Arguments commands; simple Run passes no arguments |
| `.cx` language support | Keep C# language mode for now |
| Connection discovery | Keep game-managed discovery file; no configurable endpoint for now |
| Testing and hardening | Expand extension, protocol, lifecycle and end-to-end coverage |

## 7. Change log

- **2026-12-17:** Recorded the agreed feature-parity scope and explicit decisions for A–E. Implementation remains pending.
