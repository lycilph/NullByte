# Narrative Slice Specification

**Status:** Implemented
**Area:** Rewrite stage 3 — narrow event-driven narrative slice
**Scope:** One event-triggered narrative rule, a scope-aware narrative log, Core content records and terminal visibility. No dialogue, discoveries, unlocks, JSON content loading or prestige changes.

## Context and problem

The rewrite currently implements the playable network/filesystem/hacking slice and the scripting validation slice. Core has no progression/narrative runtime, no content catalog and no narrative view, so the agreed event-subscriber rule model in `Specs/REWRITE_ARCHITECTURE_PROPOSAL.md` section 8 has not been demonstrated in running code.

This slice proves the smallest end-to-end path through the new narrative system:

1. A gameplay transition emits an event.
2. An off-thread Rx subscriber matches an event-only trigger and submits a typed command as `Actor.System`.
3. The game loop applies the rule on a later iteration, appends a narrative log entry and emits events.
4. The immutable view and terminal expose the entry to the player.

## Goals and non-goals

### Goals

- One C# progression/narrative rule triggered by a player's first successful hack.
- A reusable off-thread rule service that subscribes to `IGame.Events` and submits `ApplyRuleCommand` without reading mutable state.
- Idempotent rule completion per rule ID and scope, and a closed `LogEntryEffect(entryId)` effect that appends one narrative log entry.
- A small Core content catalog passed through `GameSetup`; rules reference content entry IDs and text templates stay in content records.
- Narrative entries in `GameView`, past-tense events for rule application and entry creation, and terminal notification plus a `journal` command that marks entries seen through a typed command.
- Tests covering the rule pipeline, idempotence, rendering, seen state, terminal behavior and an end-to-end fake-clock run.

### Non-goals

- Dialogue trees, queued dialogue scenes, reply choices, discoveries, unlocks, faction invitations or any other `RuleEffect` variant.
- JSON content files, a Presentation content loader/validator or any file I/O for content.
- Prestige, run reset, queued augmentations, or refactoring all existing gameplay state into permanent/run containers.
- WPF layout changes beyond existing terminal notification rendering. No dedicated narrative panel is added.
- New script API members or a WPF editor.

## User-visible behavior

### Trigger rule and log entry

- One starter rule has ID `rules.first-successful-hack`, scope `Permanent`, and matches `HackCompleted` where `Succeeded` is `true`. Its `Matches` predicate inspects only the event payload. It has no `CanApply` predicate and one `LogEntryEffect("entries.first-hack")`.
- The first application of the rule appends one permanent, unseen narrative log entry with definition ID `entries.first-hack`, rendered from the template `"First successful breach on {TargetHostname}. Something is listening back."` using the triggering `HackCompleted.TargetHostname`.
- Later successful hacks still match the event-only trigger, but the rule is already complete for `Permanent` scope. Reapplying it is a successful no-op: no additional entry, completion change or event.
- A failed hack (`HackCompleted` with `Succeeded == false`) does not match and produces no narrative consequence.
- The log entry is assigned a monotonically increasing numeric log entry ID starting at 1. Entries retain insertion order in the view.

### Narrative view, events and seen state

- `GameView` gains a `Narrative` section after `Operations`:
  - `NarrativeView` contains an immutable ordered array of `NarrativeEntryView` values.
  - Each entry exposes its numeric log entry ID, definition ID, rendered text, scope (`Run` or `Permanent`) and `Seen` flag.
- Applying a rule emits `RuleApplied` followed by `NarrativeEntryAdded` in that order within the same publication. `RuleApplied` identifies the rule ID and scope; `NarrativeEntryAdded` identifies the log entry ID, definition ID, rendered text and scope.
- `MarkNarrativeSeenCommand(entryId)` sets `Seen` for the identified log entry. A missing entry is rejected with `narrative-entry-not-found` and no mutation. Marking an already-seen entry succeeds as a no-op. Marking a seen entry does not emit a new event.
- Rule completion and narrative log storage are scope-aware so run-scoped state can later be replaced without touching permanent entries or completions. Existing gameplay state is not otherwise moved into permanent/run containers in this slice.

### Terminal behavior

- `CommandTerminal.Notifications` maps `NarrativeEntryAdded` to a `TerminalEntryKind.System` line prefixed with `Narrative: ` followed by the rendered entry text. Receiving the notification does not mark the entry seen.
- A new `journal` command lists all narrative entries in log order:
  - Empty log: one system line `No narrative entries.`
  - Unseen entry: `[new] ` followed by the rendered text.
  - Seen entry: the rendered text without a marker.
- After building the listing, `journal` sends `MarkNarrativeSeenCommand` as `Actor.Terminal` for each entry that was unseen when listed. A second `journal` shows the same entries without `[new]` markers.
- `journal` rejects unexpected arguments with a usage error. `help` lists `journal`.
- Existing terminal behavior is unchanged when no narrative entries exist.

## Architecture and ownership

- All state, rule matching, command/query handling, content records, narrative log and view types live in `NullByte.Core`. No WPF, I/O or Roslyn dependency is added; the project still references only `System.Reactive`.
- The rule service is a disposable Core component constructed with an `IGame` and a rule list. It subscribes to `IGame.Events`, calls `Matches` for each rule using only the event payload, and submits `ApplyRuleCommand(ruleId, triggeringEvent)` through `IGame.SendAsync` with `Actor.System`. It never reads `IGame.Current`, `IGame.Views`, `GameClock` or queries, and it does not mutate state. Disposal unsubscribes and stops further submissions. Command failures must not fault the subscription.
- `ApplyRuleCommand` executes on the game loop. The handler validates the rule ID, checks scope-specific completion, evaluates `CanApply` if present, validates every referenced content definition before mutating, marks the rule complete, applies effects and emits events. Effects apply as one command with no partial mutation on rejection.
- Rule definitions follow the target model: `ProgressionScope`, `ProgressionRule` with event-only `Matches`, optional loop-thread `CanApply` and effects; `RuleEffect` is a closed hierarchy containing only `LogEntryEffect(string EntryId)` in this slice. Mutable `GameState` is never exposed publicly.
- Content records live in `NullByte.Core/Content`: a narrative entry definition exposes its ID and text template, and an immutable content catalog holds narrative entry definitions. `GameSetup.Content` defaults to the starter catalog containing `entries.first-hack` and validates non-empty unique entry IDs and non-null templates.
- Template rendering runs on the loop when the effect is applied. Only the `{TargetHostname}` token is supported in this slice for a `HackCompleted` trigger; all other template text is preserved verbatim.
- The Presentation composition root creates the rule service alongside the runtime and disposes it before disposing the runtime. Test setup that expects narrative consequences attaches the same service explicitly; `GameRuntime` does not hide or own the service.
- `CommandTerminal` only formats views/events and dispatches commands/queries. It does not read mutable Core state.

## Implementation phases

1. **Core narrative model and command handling:** scoped narrative state, content records and starter catalog in `GameSetup`, progression rules/effects, `ApplyRuleCommand`, `MarkNarrativeSeenCommand`, narrative events, `NarrativeView` in `GameView` and template rendering.
2. **Reactive rule service and composition:** off-thread `ProgressionRuleService`, composition wiring in `App`, and unit/runtime tests proving asynchronous later-iteration application and idempotence.
3. **Terminal visibility:** notification formatting, `journal` command, help text, Presentation tests and end-to-end fake-clock verification.
4. **Documentation:** update `Docs/ARCHITECTURE.md` and `Docs/GAMEPLAY.md` to describe the implemented narrative slice and remove it from planned-only wording where appropriate.

## Acceptance criteria

- A successful hack with the rule service attached produces exactly one unseen permanent narrative entry containing the hacked hostname; the entry appears in `GameView.Narrative` and `NarrativeEntryAdded` is delivered off the loop after the triggering `HackCompleted`.
- A failed hack adds no entry. Repeated successful hacks or repeated `ApplyRuleCommand` calls for the completed rule add no entry and emit no `RuleApplied` or `NarrativeEntryAdded` event.
- `ApplyRuleCommand` with an unknown rule ID is rejected without mutation. A matching rule whose content definition is missing is rejected with `narrative-entry-not-found` without marking the rule complete or emitting events.
- The rule service submits one `ApplyRuleCommand` per matching rule per event with `Actor.System`, does not access `Current`, `Views`, `Clock` or queries, and stops submitting after disposal.
- `MarkNarrativeSeenCommand` marks the entry seen in the next published view; a missing entry is rejected with `narrative-entry-not-found`; marking an entry seen again does not duplicate entries or emit narrative events.
- Terminal `journal` lists unseen entries with `[new]`, marks them seen, and a subsequent `journal` lists them without markers. `NarrativeEntryAdded` produces a `Narrative: <text>` system notification without marking the entry seen.
- Starter content renders `"First successful breach on n00dles. Something is listening back."` for a successful hack on `n00dles` and preserves unknown tokens verbatim.
- Existing Core, Scripting and Presentation tests continue to pass.

## Verification and documentation

- Add Core tests for rule matching, command validation/idempotence, template rendering, seen state, scope-aware storage, service actor/behavior/disposal and an end-to-end fake-clock hack-to-entry flow.
- Add Presentation tests for the `journal` command, notification formatting, seen markers across two invocations and help text.
- Run `dotnet test NullByte.Core.Tests`, `dotnet test NullByte.Presentation.Tests`, then restore/build/test the full solution and `dotnet format NullByte.slnx --verify-no-changes --severity warn`.
- Update `Docs/ARCHITECTURE.md` (implemented narrative slice, view/event additions and rule service) and `Docs/GAMEPLAY.md` (implemented narrative rule/log/journal behavior). Do not add history documents or expand this slice into the full stage 3 model.

## Open questions and risks

- None blocking for this slice. Future content loading must construct the same Core content catalog; future prestige must replace only run-scoped rule completions and narrative entries.
- The off-thread service may submit duplicate commands when several events match; idempotent completion on the loop is the designed guard.
