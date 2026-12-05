# NullByte Architecture Decisions

This file records decisions that shape the new implementation. The current architectural rules are in `ARCHITECTURE.md`; the planned sequence is in `IMPLEMENTATION_PLAN.md`.

## Current implementation decisions

### 1. The new development line is a WPF rebuild

**Decision:** `master` is the development line for a new WPF implementation. The previous console implementation is preserved on `Version0_8` as a reference/release baseline and is not a dependency of the new line.

**Why:** The new implementation should be designed around the WPF experience rather than carrying forward the old host and its project structure.

**Consequence:** Reuse design knowledge and selected behavior, but re-evaluate architecture and implementation choices. Do not routinely merge the old implementation into the new line.

### 2. Keep the initial repository and solution deliberately small

**Decision:** The M0 baseline contains the WPF application and its starter test project. New projects are introduced when their architectural boundary is established and needed.

**Why:** A small baseline makes the rebuild incremental and avoids recreating the previous architecture before requirements are understood.

**Consequence (M0 baseline only):** At the end of the initial cleanup, the solution contained only `NullByte` and `NullByte.Tests`. This was a historical starting point, not a permanent constraint. Subsequent milestones introduced `NullByte.Core`, `NullByte.Domain`, `NullByte.Content`, `NullByte.ScriptApi` and their supporting test projects as their boundaries were established.

### 3. WPF is presentation, not gameplay

**Decision:** The WPF executable owns views, view models, navigation and composition. It must not become the home of game rules or persistence.

**Why:** Presentation needs to evolve without coupling gameplay to WPF.

**Consequence:** WPF should invoke application use cases and display projections rather than mutate domain entities directly.

### 4. Content definitions are separate from runtime state

**Decision:** Establish a dedicated `NullByte.Content` project early, independent of Domain and Application.

**Why:** Authored network, progression and narrative data should be reusable by the game and future content tools without loading live runtime state.

**Consequence:** Content owns definitions, schema/version information and content validation. Infrastructure handles file access/deserialization. Application maps definitions to runtime state. Save-game persistence remains a separate concern.

### 5. Script contracts are separate from the scripting runtime

**Decision:** Establish a dedicated `NullByte.ScriptApi` project before implementing a scripting runtime.

**Why:** The public surface available to scripts should be explicit and stable, rather than exposing internal game assemblies.

**Consequence:** ScriptApi contains only intentional script-facing contracts and DTOs. The future runtime references it, not Domain or WPF. Assembly separation is not itself a security sandbox.

### 6. The content editor and scripting runtime are later projects

**Decision:** Do not recreate the content editor or scripting runtime as part of the initial WPF shell.

**Why:** Their contracts depend on the new content model and application/domain boundaries.

**Consequence:** Reintroduce them in later milestones against the new architecture, not by mechanically restoring their old project references.

### 7. Preserve the release/reference branch

**Decision:** Keep `Version0_8` as the preserved previous implementation. Use `master` for the new implementation and future `VersionX_Y` branches for release snapshots.

**Why:** The previous game remains useful for reference without constraining the new design.

**Consequence:** Inspect the old implementation by switching branches or browsing history. Keep new development isolated.

### 8. Feature branches and explicit master approval

**Decision:** Use feature branches for substantial changes. Do not merge to `master` without explicit user approval.

**Why:** The user wants to review implementation and documentation changes before they become part of the main development line.

**Consequence:** Prepare reviewable branches/PRs; ask before merging.

### 9. Use monotonic game time and a fixed simulation timestep

**Decision:** Core measures elapsed game time with a monotonic `TimeProvider` and advances the simulation in fixed-duration steps. A separate accumulator retains fractional elapsed time between updates. The clock exposes a `SpeedMultiplier` (default `1.0`) that scales game time relative to real time; zero freezes game-time advancement, while negative and non-finite values are invalid. Speed changes take effect from the change point without losing or retroactively rescaling elapsed time. Explicitly paused and offline time are excluded; resuming does not catch up time spent paused.

**Why:** Fixed steps provide consistent simulation inputs and deterministic tests. A dedicated owner thread also gives asynchronous scripts a stable continuation context and prevents background/UI threads from mutating live game state.

**Consequence:** The clock measures time but does not mutate game state. Core owns the dedicated game thread, lifecycle coordination, synchronization context, game-time scheduler and fixed-step simulation runner; Domain receives explicit fixed-duration simulation steps and has no wall-clock or threading dependency. Scheduler time advances only after successful fixed steps have been processed, not directly from the clock's elapsed time. Save snapshots record this processed simulation time rather than raw clock elapsed time, so restored game state, clock and scheduler share one timeline. Reset and save restoration realign the fixed-step accumulator and scheduler timeline, discarding unprocessed backlog; pending scheduled delays are canceled because they are not part of the save model. The initial fixed step is 50 ms, the tick interval is approximately 16 ms, and no more than five steps execute per update. If the loop falls behind, it retains the complete backlog and works through it in later updates rather than discarding simulation time. A simulation failure faults the loop and does not consume the failed step.

### 10. Use structured logging abstractions in Core

**Decision:** Core uses Microsoft.Extensions.Logging abstractions and never configures a provider. The executable host configures providers. Recurring game-loop updates do not emit routine informational messages; the loop logs transitions into and out of a degraded state, including pending-step count and update duration, and logs failures with their exceptions.

**Why:** Logging should expose operational problems without coupling application logic to a particular output mechanism or flooding logs during normal operation.

**Consequence:** The WPF host currently configures the Debug provider for development output. Persistent file logging, retention policy and broader application/lifecycle diagnostics can be introduced when their requirements are clearer.

### 11. Give mutable game state one dedicated owner thread

**Decision:** A dedicated Core game thread is the sole owner of mutable live game state. Core installs a `GameSynchronizationContext` on that thread and drains a bounded batch of posted continuations each tick. Cross-thread callers use asynchronous invocation; synchronous blocking dispatch is unsupported. Game-time delays are completed by a scheduler owned by the game thread.

**Why:** This serializes simulation, state-changing commands and asynchronous script continuations without pervasive locks. It also gives `await`-based scripts a predictable execution context.

**Consequence:** Async operations started on the game thread normally resume there after `await`. `ConfigureAwait(false)` escapes that context, so stateful APIs must verify access. CPU-bound scripts still block the owner thread and require execution budgets/cancellation. Background work must return results or immutable snapshots rather than mutate live state.
 
### 12. Persist authored content identity with game saves

**Decision:** Keep content file-format versioning separate from both save-file versioning and content compatibility. The content manifest defines a stable `contentId` and a manually maintained `contentVersion`, alongside its integer `formatVersion`. When a content set is associated with a game session, save metadata records `contentId` and `contentVersion`; it does not record the content `formatVersion`. Initially, loading requires an exact match of both identity values and rejects mismatches before changing the active session.

**Why:** The format version only tells the loader how to interpret the files. It does not identify which authored servers, capabilities or progression definitions a save was created against. Two content sets can share a file format while having incompatible meaning, and a format change does not necessarily mean the gameplay content changed.

**Consequence:** The content loader validates `formatVersion` and, when historical content schemas exist, migrates content documents independently from save data. The initial v1 content format has no historical migration steps. Infrastructure adapts validated authored network definitions into Core-owned runtime definitions; Core creates the Domain network and retains the selected `contentId` and `contentVersion` for the session. Save format v2 persists those two identity values, not the content `formatVersion`. The Core session boundary compares both values exactly before restoring state, and a mismatch leaves the active session unchanged. The v1 save format predates content identity; its explicit v1-to-v2 migration marks identity as `legacy.unknown` / `unknown`, which intentionally fails compatibility with a selected content set rather than guessing. Content and save migrations remain independent.


## Legacy decisions — retained for historical reference only

The following decisions describe the previous console implementation. They are not automatically requirements for the WPF rebuild. Revisit each only if the new design has a concrete need for it.

- The old Core game thread and synchronization-context implementation were inspected and used as a design reference for the new dedicated-thread ownership model. The current implementation is new Core code, not a dependency on the old branch.
- The old runtime used shared activity lifecycles, a virtual filesystem, explicit save migrations and a Core scripting API.
- The old script runtime used Roslyn, a practical in-process sandbox and compile-time restrictions. Its documented limitations remain relevant if scripting is redesigned, but its implementation is not carried forward.
- The old console host owned session replacement and terminal rendering/input.
- The old external editor integration used a WebSocket/JSON protocol and a VS Code virtual filesystem.
- The old game had server IDs distinct from mutable hostnames, cloud servers, purchased programs/ports, factions, augmentations, prestige and a branching SYSTEM narrative model.

Detailed rationale for these historical features can be recovered from the `Version0_8` branch and its documentation. Do not extend the numbered legacy decision list as if it were the active architecture.
