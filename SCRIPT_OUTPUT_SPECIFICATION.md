# NullByte Script Process Output — Specification

**Status:** Draft v0.1 — for review before implementation
**Date:** 2026-12-13

This document specifies per-script-process output for the C# scripting runtime: `nb.Print` writes to the
owning process's retained log, and a new `nb.TPrint` writes to the terminal transcript (as `Print` does
today). The process log is viewable three ways: a new terminal `tail <pid>` command, the builtin editor's
Output panel, and a GUI Process Logs page reached from the workspace menu.

Decisions already taken (2026-12-13): all three viewing surfaces are in scope; retention is session-only
and bounded; `TPrint` is terminal-only and is **not** recorded in the process log; the method is named
`TPrint` (PascalCase, consistent with the rest of `IScriptApi`).

Related documents: `ARCHITECTURE.md` (scripting sections), `CODEBASE.md` (ScriptApi, terminal commands,
editor), `EDITOR_SPECIFICATION.md` (Output panel), `DECISIONS.md` ## 41–49 (scripting), the Game Design
Document §4.6 (API table already lists `Print`, `Tprint` under Output). Treat the implementation as
authoritative where older documents differ.

---

## 1. Purpose

Long-running background scripts currently flood the terminal with every `Print`, interleaved with the
player's own commands and with each other, and there is no way to inspect what a specific process said.
This spec gives each launched script process its own output log (the model Bitburner players know as
`print` vs `tprint` + `tail`), while keeping an explicit escape hatch — `TPrint` — for output the player
genuinely wants in the terminal.

In scope: the `Print`/`TPrint` channel split, bounded per-process log retention in the scripting host,
the Core port changes that carry it, terminal `tail`, editor Output routing, and the GUI Process Logs
page with its menu entry.

Out of scope for v1: `tail -f` follow mode; a script-facing log-read API (§11); persisting logs in saves
(§6); editor Output sheet size management (§8).

## 2. Current state (verified in code, 2026-12-13)

There is exactly one output path today, and it ends in the terminal transcript:

```
nb.Print(x) → ScriptApiAdapter.Print          (cancellation check; value?.ToString() ?? "")
            → Action<string> print callback    (wired in ScriptService.StartCoreAsync, ScriptService.cs:138)
            → ScriptService.PublishOutput(pid, line) → IScriptLauncher.ProcessOutput event
            → App.xaml.cs handler appends TerminalOutputEntry(line, TerminalOutputKind.Script)
```

Facts that shape the design:

- `Print` bypasses the Core command pipeline: `IScriptApi`'s own docs list print callbacks (with direct
  snapshot reads and the in-memory process table) as the exceptions to "route gameplay calls through the
  same Core command/query pipeline". The channel split stays in the scripting host the same way; no
  game-owner-thread, Domain, or command-machinery involvement.
- `IScriptLauncher.ProcessOutput` is `Action<int, string>` — pid + raw line, **no channel**. Every
  subscriber receives every `Print` from every process.
- `ScriptProcess` holds pid/filename/host/args/threads/RAM/state/cancellation — **no output storage**.
  `ScriptProcessManager.RemoveCompleted()` runs at the start of each launch and deletes finished
  processes, after which even their `ScriptProcessInfo` is gone.
- `IScriptLauncher.ProcessesRunning(hostname)` returns running processes only; terminal `ps` and
  `nb.PsAsync` mirror it (filename/PID/threads/state/args).
- The editor subscribes to Started/Completed/Failed/Killed/Terminated but **not** output; the comment on
  `EditorWorkspaceViewModel.OutputLines` reads "Script Print output lives in the Workspace terminal
  instead." Only failures reach its Output panel.
- Process failure lines are appended to the terminal (App) and the editor Output panel today and stay so.
- Saves keep only launch records (`IScriptProcessPersistence`, DECISIONS ## 48); a loaded script restarts
  from the top under a **new PID**. Logs are execution state and are never persisted (§6).
- The GDD API table (§4.6) already lists `Print`/`Tprint`; the legacy `Version0_8` branch implemented
  only terminal-bound `Print`. No authored starter scripts in `Content/` use `Print`.

## 3. New semantics

| Call | Destination | In process log? | In terminal transcript? |
|---|---|---|---|
| `nb.Print(x)` | Owning process's retained log | Yes | No |
| `nb.TPrint(x)` | Terminal transcript (`TerminalOutputKind.Script`) | No | Yes |
| Process failure (exception) | Terminal + editor Output (unchanged) | No | Yes |

Both methods otherwise keep today's contract: `void M(object? value)`; `value?.ToString()`, empty line
for null; cancellation checked **before** writing (throws `OperationCanceledException`); synchronous; no
`await`. `ScriptService.PublishOutput`'s per-handler exception isolation (`TraceError`, never fault the
script) is preserved for both channels.

## 4. ScriptApi (`NullByte.ScriptApi/IScriptApi.cs`)

- `Print(object?)` — unchanged signature and `[RamCost(0.1)]`. Documentation updated: *"Writes a line to
  this process's log (see `tail`, the editor Output panel, and the Process Logs page). Does not appear
  in the terminal."*
- New `TPrint(object?)` — `[RamCost(0.1)]`. Documentation: *"Writes a line to the terminal transcript.
  Not recorded in this process's log."*
- RAM accounting needs no analyzer change: `ScriptRamAnalyzer` counts distinct `[RamCost]` methods by
  containing type + method name, so a script using both pays 0.1 + 0.1 GB (per thread, × launch threads).
  Existing Print-only scripts keep their current cost.
- The `RunAsync` documentation sentence claiming a child's output *"goes to the same terminal output as
  this script"* is rewritten: a child process has its **own** log; its `TPrint` lines go to the terminal.

## 5. Core contract (`NullByte.Core/Scripting/IScriptLauncher.cs`)

Terminal commands and Presentation reach scripting only through this port, so the typed output and log
retrieval live here:

```csharp
public enum ScriptOutputKind { Log, Terminal }

public sealed record ScriptProcessOutputInfo(int Pid, ScriptOutputKind Kind, string Text);

public sealed record ScriptProcessLogSnapshot(
    ScriptProcessInfo Process, IReadOnlyList<string> Lines, int DroppedLines);
```

- `ProcessOutput` changes from `Action<int, string>` to `Action<ScriptProcessOutputInfo>`. Every
  implementation is updated in the same change: `ScriptService` and its `ChildLauncher` forwarder,
  `NullScriptLauncher` (Core), `FakeScriptLauncher` (Presentation.Tests), and the stubs in
  Core/Scripting tests.
- New synchronous, thread-safe members (same calling discipline as `ProcessesRunning`/`Kill` — callable
  from the terminal thread and UI while script threads publish):

  ```csharp
  ScriptProcessLogSnapshot? GetProcessLog(int pid);
  IReadOnlyList<ScriptProcessLogSnapshot> RetainedProcessLogs();
  ```

  `GetProcessLog` returns null for an unknown or pruned pid. `RetainedProcessLogs` covers all hosts,
  running and retained-finished processes, and exists for the GUI viewer. (Naming is open to review
  during implementation; the shape is normative.)
- `NullScriptLauncher` returns null/empty, so `tail` in a scripting-less session reports scripting as
  unavailable, consistent with `run`.

## 6. Scripting host (`NullByte.Scripting`)

### 6.1 Adapter

`ScriptApiAdapter`'s single `Action<string> print` constructor parameter becomes one typed callback,
`Action<ScriptOutputKind, string> output`, keeping append-then-publish ordering in a single place in
`ScriptService`. `Print` reports `Log`; `TPrint` reports `Terminal`. There are exactly two production
construction sites (`ScriptService`, and the test-only `SourceScriptHost`).

### 6.2 Log store

Logs live in a store decoupled from `ScriptProcess` objects — inside `ScriptProcessManager` or a sibling
owned by `ScriptService` — keyed by PID to (immutable `ScriptProcessInfo` snapshot, bounded ring
buffer, dropped-line count). Decoupling is deliberate: DECISIONS ## 46 removed finished processes
promptly so retained execution tasks do not pin collectible assembly load contexts; the log store holds
only strings and info records, so retention stays cheap and bounded.

- **Line cap:** 1,000 retained lines per process; oldest lines are dropped and counted in
  `DroppedLines`. *(Proposed values; tune in review.)*
- **Finished retention:** when a process finishes, its log is retained until 20 finished logs are kept,
  then the oldest finished logs are pruned FIFO. Running processes are never pruned. *(Proposed.)*
- **Ordering:** for the `Log` channel the line is appended to the store **before** the event is raised,
  so a subscriber that immediately calls `GetProcessLog` sees it. Appends are lock-guarded (a script may
  print from parallel continuations); per-process lines appear in call order.
- **Lifecycle:** terminal-state publication in `RunAndObserveAsync` stamps the final `State` into the
  snapshot. Session replacement (`OnSessionChanged` → `KillAll`) and `Dispose` **clear the entire
  store** — retained logs never leak across game sessions.
- **Persistence:** none. `CaptureProcesses`/`IScriptProcessPersistence` are unchanged; a script restarted
  from a save gets a new PID and an empty log, and `ProcessRestartAttempted` reporting is unchanged.

### 6.3 Publishing

`PublishOutput(pid, kind, line)` raises the typed event on the caller's (script execution) thread, as
today. `TPrint` (Terminal kind) never touches the store.

## 7. Terminal: `tail` (`NullByte.Core/Terminal/Commands/Scripts.cs`)

Registered alongside `run`/`mem`/`free`/`ps`/`kill`/`killall`:

- Syntax: `tail <pid> [-n <count>]` — default all retained lines; `-n` shows the last *count*.
- PID is the lookup key (session-unique, global across hosts). This is deliberate: filename-based lookup
  is ambiguous when the same file runs with different args, and `kill <pid>` already establishes
  pid-addressed process tooling.
- Output: a header line `Log for PID 12 (tools/farm.cx on n00dles, Completed):`, then the lines
  verbatim; a trailing `… (N earlier lines discarded)` when `DroppedLines > 0`; `Process 12 has no log
  output.` for an empty log; System-kind `No retained process with PID 12.` for unknown/pruned pids;
  invalid pid mirrors `kill` (`Not a valid pid: […]`).
- PID completion from retained processes is a nice-to-have using the existing completer infrastructure.
- `tail -f` is deferred (§11): the dispatcher is synchronous, and follow mode needs a session-level
  subscription design.

## 8. Editor Output panel (`EditorWorkspaceViewModel`)

- Subscribe to the typed `ProcessOutput` (unsubscribe on dispose like the existing lifecycle handlers).
- Append **Log-kind** lines only for processes matching an open script document (the same
  hostname+path tracking `SyncRunningState` uses for Run/Stop), prefixed `[{pid}] ` so interleaved
  processes stay distinguishable. Marshal to the dispatcher via the existing `RunOnDispatcher`.
- On editor Run, select the Output tab and expand the panel (mirroring how run failures surface), so
  output appears where the script was launched.
- `TPrint` lines are **not** appended here — the channel split is identical in every surface. Existing
  editor messages (Running/Killing/failed) are unchanged; the line-96 comment is updated.
- `ClearOutput` clears the panel sheet only; the stored log (and `tail`) is unaffected.
- Known limitation (documented, not fixed in v1): `OutputLines` is unbounded (pre-existing); a chatty
  script can grow the sheet past the store's 1,000-line cap.

## 9. GUI Process Logs page (Presentation)

Follows the Botnet/CloudServers page pattern:

- `WorkspaceMenuViewModel`: new `ShowProcessLogs` `[RelayCommand]` and `ProcessLogsRequested` event;
  a **Process Logs** button in the workspace menu alongside Botnet/Cloud Servers.
- `WorkspaceViewModel`: subscribes and sets `MainContent` to the page view model — the same
  event + content-switch wiring as `BotnetRequested`/`ShowBotnet`.
- New files in the feature folders (`ViewModels/Workspace/ProcessLogsViewModel.cs`,
  `Views/Workspace/ProcessLogsView.xaml`), mapped through the shared data-template resources. The view
  model is a DI singleton registered in `App.xaml.cs` (like Botnet), so its subscriptions live for the
  session.
- Page contents: a list of retained processes (PID, filename, hostname, state, threads, line count /
  discarded indicator), newest first; selecting one shows its lines in a read-only monospace list.
  Live-updates via `ProcessOutput` + lifecycle events (dispatcher-marshalled, editor-VM pattern);
  **Kill** button enabled for a selected running process (`IScriptLauncher.Kill`); empty-state text when
  nothing is retained; list clears/re-queries on session change. Initial population uses
  `RetainedProcessLogs()`.

## 10. App wiring (`App.xaml.cs`)

The existing output handler now appends to the terminal **only when `Kind == Terminal`** (still
`TerminalOutputKind.Script`); Log-kind events are ignored there. The failure handler, restart handler,
and disposal unsubscription are unchanged in shape.

## 11. Deferred / future work

- `tail -f` follow mode in the terminal.
- A script-facing read API (`nb.GetProcessLog(pid)`-style). `ChildLauncher` forwards the new port
  members to the service regardless, so adding the ScriptApi surface later needs no host change.
- Editor Output sheet bounding.

## 12. Alternatives considered

- **Keep `Print` → terminal, add a separate log method instead** — rejected: the requested semantics are
  the Bitburner/GDD model (`Print` = script log, `TPrint` = terminal).
- **Two events** (`ProcessLogOutput` + `ProcessOutput`) instead of one typed event — rejected: a single
  typed record keeps append-then-publish ordering in one place and avoids a permanent dual API.
- **Persist logs in the save** — rejected: logs are execution state (never persisted, DECISIONS ## 48;
  AGENTS.md). A restarted script re-runs from the top, so a carried-over log would also be misleading.
- **Filename-based `tail`** — rejected for v1: ambiguous under multiple instances/args; PID matches
  `kill` and `ps` output.

## 13. Breaking change & migration

`Print` changes destination for existing player scripts: scripts that used it as their only feedback now
write to a log instead of the terminal. This is the intended feature, with mitigations in scope: `run`
and editor-Run already announce `Running … (PID n)`; process failures still reach the terminal and the
editor; the log is reachable in three places. No save-format change; no authored `Content/` scripts use
`Print` (verified). Tests that use `Print` as their observation channel migrate per §14.

## 14. Test plan

Test names follow `MethodName_StateUnderTest_ExpectedBehavior`; reusable setup stays in each project's
`Infrastructure/`.

- **NullByte.Scripting.Tests**
  - `ScriptServiceTests`: Print lands in `GetProcessLog` and raises only Log-kind events; TPrint raises
    Terminal-kind and is absent from the log; parent/child logs are separate; null prints an empty line;
    the line cap drops oldest and reports `DroppedLines`; finished logs are retained then pruned past
    the finished cap; session replacement clears the store; a save-restarted script has a new PID and an
    empty log.
  - `SourceScriptHostTests`: `SourceScriptHost` gains channel-separating callbacks (the existing
    single-callback overload forwards both channels, so current tests keep working); Print-then-cancel
    throws for both methods.
  - `ScriptCompilerTests`: TPrint is RAM-counted; Print+TPrint costs base + 0.2.
- **NullByte.Core.Tests** — `ScriptTerminalCommandTests`: `tail` for a known pid, `-n`, empty log,
  unknown/pruned pid, invalid pid; command registry/`help` includes `tail`.
- **NullByte.Presentation.Tests** — `FakeScriptLauncher` gains retained-log storage and typed
  `RaiseOutput`; editor tests: tracked-document Log lines appended with pid prefix, untracked and
  TPrint lines not appended, failures unchanged; `ProcessLogsViewModel` tests: list/select/live-append/
  kill/session-clear; menu command raises `ProcessLogsRequested`.
- **Architecture.Tests** — no new dependency edges (Core port already exists; Presentation→Core,
  Scripting→Core unchanged); must pass unmodified.

## 15. Documentation updates (with implementation)

- `DECISIONS.md`: new entry (#50) — per-process logs, `TPrint`, retention caps, no persistence.
- `ARCHITECTURE.md`: scripting section (typed output, log store, `tail`).
- `CODEBASE.md`: ScriptApi method list, terminal script commands, editor Output note.
- `IMPLEMENTATION_PLAN.md` / `ROADMAP.md`: M9 note for the output split.
- Game Design Document §4.6: define `Print` (process log) vs `Tprint` (terminal) semantics.
- `EDITOR_SPECIFICATION.md`: Output panel now also receives tracked processes' `Print` lines.
- `NullByte.ScriptApi` XML docs (§4) and the `RunAsync` doc correction.

(`wiki/` is generated output — never edited by hand.)

## 16. Implementation slices

1. **Core + Scripting + ScriptApi**: typed output DTO/event, log store, `TPrint`, adapter refactor,
   App handler now filters by kind (compile-forced). Scripting tests.
2. **Terminal `tail`** + Core tests + registry/help.
3. **Editor Output subscription** + Presentation tests.
4. **GUI Process Logs page + menu button** + Presentation tests.
5. **Documentation pass** (§15).

Slices 1+2 should land together — slice 1 alone is the user-visible break with no way to read a log.

## 17. Acceptance criteria

- [ ] `nb.Print` output no longer appears in the terminal transcript; `nb.TPrint` does, exactly as
      `Print` did before (kind `Script`, text/null handling, cancellation behaviour).
- [ ] `tail <pid>` prints a retained process's log with header/dropped-lines handling; unknown,
      empty, and invalid pids produce the specified messages.
- [ ] Editor-launched (and terminal-launched, for open documents) `Print` lines appear in the editor
      Output panel with pid prefixes; `TPrint` lines never do.
- [ ] The workspace menu has a Process Logs entry; the page lists retained processes across hosts,
      shows the selected log live, and can kill a running selection.
- [ ] Logs survive process completion (bounded), are cleared on session replacement, and are never
      written to a save; a restarted script starts with an empty log under a new PID.
- [ ] U
...[truncated 732 chars]