> **Historical record — implemented and not maintained.** Phases 0–3 and approved follow-on work are complete. This file preserves design rationale and acceptance history; consult `ARCHITECTURE.md`, `CODEBASE.md` and the implementation for current behavior.

# NullByte Built-in Editor — Specification

**Status:** Approved v0.5 — **Phases 0–3 implemented; unsaved-buffer RAM measurement approved for consolidation**
(Phase 1: shell page, Explorer, tabs, save/save-as, breadcrumbs/File Info/status
bar, guarded close. Phase 2: RAM pill/panel, save-then-run/stop, per-document
Problems + Output bottom panel with splitter/collapse. Phase 3: final help text,
shortcut audit, Dark+Light theme verification, layout/icon polish.)

**Historical record:** Phases 0–3 are implemented; `ARCHITECTURE.md` is the live description of the editor. This specification is retained as the design record.

**Revision note (v0.5, 2026-12-13):** Unsaved-buffer RAM measurement approved. Script Memory now analyses the active document's in-memory source, including unsaved edits; debounced edits, immediate activation/save/run refreshes, per-document diagnostics, and stale-result protection are normative (§8.3, §10, §15). The scripting boundary must accept source text while resolving `#include` files from the document's origin-server VFS. This supersedes the saved-file-only rule in v0.4.

**Revision note (v0.4, 2026-12-12):** Spec approved for implementation. Routing
decision recorded in §5.2 (eager singleton resolution). Prior note (v0.3): all former
open questions resolved (§16):
guarded application close when tabs are dirty (§5.4 — new behaviour vs. today),
string-parsing diagnostics for MVP, empty new scripts, tooltip-only RAM pill, and
the status bar trimmed to values we actually know (§8.8).

**Revision note (v0.2, 2026-12-12):** Plain text documents (`.txt`) are first-class:
same editing as scripts, but no compile diagnostics, RAM measurement or Run (see §7.7).
Problems are stored **per document**. *Run Script* is **disabled with a tooltip** for
plain documents. *Reveal in Explorer* and the editor-hosted Terminal tab are
**intentionally cut from scope** (§2). File Info *Size* is defined as the UTF-8 byte
count of the current buffer (§8.5).
**Date:** 2026-12-12
**Visual reference:** Provided mockup — a neon-green, VS Code-style code editor window
(Explorer tree on the left, tabbed editor in the centre, RAM/Quick Actions panel on the
right, Problems/Output/Terminal/Debug Console panel at the bottom, File Info panel under
the Explorer, and a status bar along the bottom edge).

This document specifies the full-window, shell-level replacement for the current in-game
editor. It is the file we iterate on before implementation. Where this spec and the
mockup disagree, the spec wins; the mockup is a layout/appearance reference, not a
functional one (see §3 for the deliberate differences).

Related documents: `ARCHITECTURE.md` (editor/VFS sections), `CODEBASE.md` (Core files and
WPF presentation sections), `WPF_CONVENTIONS.md`, `ROADMAP.md` §6 (M7.5),
`DECISIONS.md`. Treat the implementation as authoritative where older documents differ.

---

## 1. Purpose

Replace the current single-document editor page inside the Workspace (M7.5, AvalonEdit
with a path text box, Open/Save buttons and a find/replace row) with a full-window
editor that:

- occupies the whole shell content area as its own navigated page, like VS Code does;
- lets the player browse the connected server's virtual file system in an Explorer tree;
- edits several files at once as tabs, with dirty tracking, undo/redo per document and
  find/replace;
- shows the server's script-RAM usage and offers one-click **Run Script** / **Save**;
- surfaces compile/run diagnostics in a per-document Problems panel, with an Output log
  for editor/run status (script `Print` output continues to the Workspace terminal
  transcript, as today).

The editor remains a **gameplay surface**, not a developer tool that happens to be
themed: it reads and writes the same per-server virtual files (`VirtualFileSystem`) that
terminal commands and scripts use. There is no second storage model and no access to the
host file system.

## 2. Goals and non-goals

### Goals

1. Full-window editor page reachable from the Workspace and from the terminal `edit`
   command, with a clear way back to the Workspace.
2. Explorer tree of the **currently connected server**, lazily expanded, refreshed on
   demand and after relevant changes.
3. Multi-tab editing of virtual text files — `.cs` scripts and plain files such as
   `.txt` alike — with per-tab dirty state, close prompts, save (Ctrl+S) and save-as
   for untitled/foreign documents. Script-only tooling (Run, RAM measurement,
   diagnostics) applies to `.cs`/`.cx` documents only (§7.7).
4. Syntax highlighting appropriate to the file type (C# for `.cs`, plain for `.txt`),
   breadcrumbs, caret line/column, current-line highlighting — all theme-aware
   (Dark and Light).
5. Right-hand panel with live server RAM usage, the active script's measured RAM cost,
   and Quick Actions (Run, Save).
6. Bottom panel with Problems (per-document diagnostics) and Output (editor/run log).
7. File Info panel (name, size = UTF-8 byte count of the current buffer, modified,
   path) for the active document.
8. Status bar: server/host identity, saved/unsaved state, Ln/Col, language — only
   values the editor genuinely knows (§8.8).
9. All state changes go through the existing Core typed commands/queries on the game
   owner thread. Presentation never touches Domain or the VFS directly.

### Non-goals (explicitly out of scope for this feature)

- JavaScript (or any new scripting language) — see §3.
- Editing files on servers other than the currently connected one.
- A debugger / Debug Console with breakpoints, stepping or variable inspection
  (the mockup tab is deferred — see §8.4).
- Split editor panes, the `...` overflow menu, and the mockup's split-view button.
  (Layout hooks may keep the buttons visible-but-disabled in a later phase; they must
  not be fake-functional.)
- IntelliSense/completion, go-to-definition, hover tooltips from Roslyn.
- Host-file-system import/export, including the mockup's *Open Folder* quick action
  and a *Reveal in Explorer* action. The game has no host folders, and the reveal
  action was cut from scope in v0.2.
- A terminal hosted inside the editor page. The bottom panel is Problems + Output
  only; the (single, shared) terminal stays in the Workspace (§8.4). Script output
  is read there, as today.
- Git/branch integration (the mockup's `main` branch is mapped to the connected
  server's hostname — §9).
- Persisting tabs, caret positions or dirty buffers across application restarts or
  save/load. Open documents are presentation state, like today.
- Autosave of buffers into the VFS (dirty buffers live only in memory until Save).

## 3. Decisions already made (mockup → reality mapping)

The following were agreed when this spec was commissioned:

| # | Decision | Consequence |
|---|---|---|
| D1 | **Adapt the mockup to C#.** The mockup's JavaScript (`init.js`, `console.log`) is illustrative only. | Scripts are `.cs` and the legacy `.cx` extension; highlighting, diagnostics, RAM measurement and Run use the existing Roslyn compiler, `#include` support, security/RAM analyzers and `ScriptApi` (`nb.HackAsync()`, `nb.Print(...)`, …). No new language runtime. Other text files (`.txt`, `.json`, `.md`, …) are editable as plain documents (§7.7). |
| D2 | **Shell-level full-window page.** The editor replaces the shell's `Current` view model (its own navigated page), instead of living inside the Workspace's `MainContent` column. | New top-level view model + view, registered in DI and `ViewTemplates.xaml`; entered from Workspace menu and terminal `edit`; breadcrumb `Workspace > Editor` goes back. |
| D3 | **Explorer scope: currently connected server only.** | Root is `/` on the player's current server; re-roots on `connect`/`home`/session change. Reuses `EditorFileCommand` (current-server only) unchanged. Cross-server editing is a future Core feature, not this one. |
| D4 | **Run = save, then run the file.** | Quick Action *Run Script* saves the active `.cs` document first (aborting if the save is rejected), then calls `IScriptLauncher.StartAsync(hostname, path, args, threads)` with the per-document picker values ( §11.4). Output goes to the shared terminal transcript; diagnostics go to Problems. |
| D5 | **Multi-tab MVP.** | Multiple documents open simultaneously, each with its own AvalonEdit document (undo stack, caret, selection and scroll position). Not a single-document restyle. |

Deliberate mockup changes that follow from D1–D5:

| Mockup element | In-game meaning |
|---|---|
| `init.js`, `JS` badge, *JavaScript* in status bar | `.cs` files, `CS` badge, *C#* in status bar |
| `console.log(...)` sample code | C# `ScriptApi` code, e.g. `await nb.HackAsync();` / `nb.Print(...)` |
| Explorer root folder `home` | The connected server's hostname (e.g. `home`) labelling the VFS root `/`; its children are the server's real root entries |
| RAM `12.5 GB / 64.0 GB (20%)`, *Script Memory 1.2 MB* | Connected server's `RamGb` total vs. RAM reserved by live script processes (`IScriptLauncher.GetUsedRam`), and the active script's measured cost (GB, per existing `mem` semantics: 1.6 GB base + per-API-method costs, including `#include`d files) |
| Branch `main` in status bar | Connected server hostname |
| *Open Folder* quick action | Cut from scope (v0.2) — the game has no host folders |
| *Terminal* / *Debug Console* bottom tabs | Cut/deferred — no terminal is hosted in the editor (it stays in the Workspace) and no debugger exists (§8.4) |

## 4. Current implementation this replaces

Today (M7.5, implemented — this spec does not change its Core contracts):

- `NullByte.Presentation/ViewModels/Workspace/EditorViewModel.cs` — single document:
  `Text`, `FilePath` text box, dirty tracking vs. `savedText`, open/save through
  `GetFileContentQuery` / `EditorFileCommand`, session+server identity guard and
  modified-timestamp conflict check on save, discard confirmation via
  `IUserDialogService`.
- `NullByte.Presentation/Views/Workspace/EditorView.xaml(.cs)` — AvalonEdit host with
  C# highlighting themed via `Editor*Brush` resources, view-owned undo/find/replace,
  Ctrl+F/H/Z/Y handling.
- `WorkspaceViewModel` swaps it in as `MainContent` (menu *Editor* button; terminal
  `edit <file>` → `TerminalViewModel.EditorOpenRequested` → `WorkspaceViewModel.
  OnEditorOpenRequested` → `OpenFileAsync(path, createIfMissing: true)`).
- Core: `EditorFileCommand`/`EditorFileCommandHandler` (read/write on the *current*
  server, paths resolved against the working directory, `ExpectedServerId` and
  `ExpectedModifiedAt` guards returning structured rejections
  `server-changed`, `file-changed`, …), `GetDirectoryListingQuery` (one directory),
  `GetFileContentQuery`, `GetPlayerProfileQuery`, `GetServerDetailsQuery`.
- Domain: `VirtualFileSystem` per server (case-sensitive paths, ≤256 chars, ≤8 levels,
  created/modified timestamps, parent directories auto-created on write).

**This feature is a Presentation-layer replacement.** The MVP needs **no Core or
Domain changes** (§11 lists possible follow-ons). The existing single-document
`EditorViewModel` behaviour (dirty prompts, session/server guards, timestamp conflict)
is a requirement to preserve inside the new multi-tab model, re-expressed per document.

## 5. Navigation and lifecycle

### 5.1 Placement

- New shell-level page: `EditorWorkspaceViewModel` (name indicative) under
  `ViewModels/Editor/`, view under `Views/Editor/`, mapped in
  `Resources/Templates/ViewTemplates.xaml`, hosting layout composed of child view
  models through implicit data templates per `WPF_CONVENTIONS.md`.
- The MahApps shell window chrome (title bar, `NullByte` caption, window commands)
  stays as it is. The mockup's top bar becomes an **in-page header row** at the top of
  the editor view (§8.1) — we do not rebuild the window chrome.
- The old Workspace editor page is removed: `WorkspaceMenuViewModel.ShowEditor`
  raises an editor-navigation request handled by `ShellViewModel`. The shell opens the
  editor as a temporary full-window destination, retaining the exact originating page
  instance for return. `WorkspaceViewModel` has no editor field or `ShowEditor()`.

### 5.2 Entry points

1. **Workspace menu → Editor**: the shell opens the editor as a temporary destination.
   The originating page remains alive and is restored by the editor's Back command.
2. **Terminal `edit <path>`**: unchanged command (`TerminalResult.OpenFileInEditor`);
   the presentation request is now satisfied by the editor page: resolve-or-create the
   file (existing `createIfMissing` semantics), open/activate its tab, and request
   temporary shell navigation to the editor if it is not already active. The originating
   page is retained and restored by Back. Issued from the Workspace terminal (the editor
   hosts no terminal of its own).
   Implementation note: `TerminalViewModel.EditorOpenRequested` currently has exactly
   one subscriber (`EditorWorkspaceViewModel`). **Decision (v0.4, approved):** the
   composition root eagerly resolves the editor workspace singleton after building
   the provider (mirroring the existing eager `IScriptLauncher`/`ITerminalSession`
   resolution in `App.ConfigureServices`), so its subscription is attached before any
   terminal `edit` can be issued; `WorkspaceViewModel` does not subscribe.
   `INavigationService` keeps its parameterless `NavigateTo<T>()` — no
   navigation-parameter framework is introduced.
3. **Explorer click**: opens/activates the tab (§7).

### 5.3 Lifetime and state persistence

- The editor view model is an **application-lifetime singleton** (like
  `TerminalViewModel`/`StatsViewModel`), so open tabs, dirty buffers and Explorer
  expansion survive navigating Workspace → Editor → Settings → Editor within one
  application run. It is constructed once by DI; its event subscriptions (game session
  change, game events, script-launcher events, terminal editor-open requests) are owned
  for the app lifetime and disposed with the provider at shutdown.
- Temporary full-window navigation is owned by `ShellViewModel` and retains one
  originating page instance while the temporary destination is active. The same
  mechanism is used by SYSTEM and Editor. Ordinary navigation still disposes transient
  pages; the application-lifetime Editor singleton remains owned by the DI container.
- Returning *Back* to the Workspace does not close documents or prompt; dirty tabs are
  simply still open when the player returns.

### 5.4 Leaving and closing

- **Back**: the editor header returns to the exact page instance from which the editor
  was opened. Session/clock keep running; nothing is saved implicitly.
- **Settings gear**: navigates to `SettingsViewModel` (today Settings' back button
  always returns to Workspace; returning to the editor afterwards is one menu click —
  acceptable for MVP, see §16, Q4).
- **Application close with dirty tabs (guarded close)**: closing the window — by the
  title-bar button or by the terminal `exit` command, which funnels through the same
  path — while any tab is dirty first asks for confirmation ("Unsaved changes in
  N document(s) will be lost. Close anyway?", YES/NO via `IUserDialogService`).
  **NO** cancels the close: the app keeps running, tabs/buffers intact, and a later
  close retries the prompt. **YES** proceeds with today's shutdown sequence
  (final autosave, service disposal). Clean/no tabs → no prompt, closes as today.
  Implementation shape: the editor VM exposes the dirty check + confirmation (so it
  is unit-testable with fake dialogs); `App.OnMainWindowClosing` consults it before
  disposal while the first close is still cancelled. This is new behaviour vs. the
  current editor, which closes silently.

## 6. Layout overview

The editor page is a grid inside the shell `ContentControl`:

```text
┌──────────────────────────────────────────────────────────────────────────────┐
│ Header:  ⌂ Workspace > Editor                     [RAM pill]  ?  ⚙            │
├──────────────┬───────────────────────────────────────────────┬───────────────┤
│ Explorer     │ Tabs:  [CS init.cs ×][+]          [split][···] │ RAM Usage     │
│  ⟳           │ Breadcrumb: ⌂ home > scripts > init.cs        │ 12.5/64 GB    │
│  ▾ home      │ ┌───────────────────────────────────────────┐ │ ▓▓▓░░ 20%     │
│    ▸ logs    │ │ 1 // Initialize…                          │ │ Script Memory │
│    ▾ scripts │ │ 2 await nb.HackAsync();                   │ │ 1.60 GB  (i)  │
│      init.cs │ │ 3 nb.Print("Welcome to NullByte!");       │ │               │
│    config/   │ │                                           │ │ Quick Actions │
│              │ └───────────────────────────────────────────┘ │ ▶ Run Script  │
│              │ Problems 0   Output                             │ 💾 Save File  │
│              │ ────────────────────────────────────────────  │               │
├──────────────┴───────────────────────────────────────────────┴───────────────┤
│ File Info (under Explorer)         (bottom panel spans centre+right)         │
├──────────────────────────────────────────────────────────────────────────────┤
│ ⌂ home │ ✓ Saved: init.cs                    Ln 2, Col 5  C#  │
└──────────────────────────────────────────────────────────────────────────────┘
```

In the mockup the bottom panel spans centre+right while *File Info* sits under the
Explorer. We keep that: left column = Explorer over File Info; centre+right column =
editor over bottom panel; right panel spans the editor row only (above the bottom
panel). Column widths follow the mockup proportions (Explorer ≈ 220, right panel
≈ 260) and may be adjustable later; only the bottom-panel splitter is MVP (§8.4).

## 7. Document and tab model

### 7.1 Tabs

- Each open file is a tab: extension badge, header `<server>:<filename>` (its origin
  server — see §11.3; untitled tabs show just their label), dirty indicator (dot
  replacing the close `×` on hover, VS Code-style), click to activate, `×` to close.
- `+` creates a new **untitled** tab (`Untitled`, then `Untitled-1`, …). Untitled tabs
  have no path/server identity until first save (§7.4).
- Closing a dirty tab asks for confirmation (existing
  `IUserDialogService.ConfirmAsync` discard flow). Closing the active tab activates
  its right neighbour, else its left, else the empty state (§7.6).
- Opening an already-open file activates its existing tab (no duplicates). Identity is
  (game session instance, server ID, canonical root-relative path).
- Tab order is opening order; no drag-reordering in MVP.

### 7.2 Per-document state (`EditorDocumentViewModel`, indicative)

| State | Meaning |
|---|---|
| `Game` (originating `IGame`), `ServerId`, `Hostname` | Where the file was opened from. Guards mirror today's single-document logic. |
| `Path` (canonical, no leading `/`; `null` if untitled) | VFS path, e.g. `scripts/init.cs`. |
| `Text` / saved-text snapshot, `IsDirty` | Dirty = text differs from last opened/saved content (exact-string comparison, as today). |
| `OpenedModifiedAt` | VFS modified timestamp at open/last save; sent as `ExpectedModifiedAt` on save. |
| Caret line/column, per-document find state | Restored when the tab is re-activated. |
| `FileStatus` | Last open/save/error message for this document. |
| `IsScript` / language name | Derived from the path extension (§7.7); recomputed on open and save-as. |
| `Diagnostics` (per-document problems) | Diagnostics from this document's last RAM measurement / run attempt (§8.4). Always empty for plain documents. |

### 7.3 AvalonEdit hosting (the one control, many documents)

There is **one** `TextEditor` control in the view. Each tab owns an AvalonEdit
`TextDocument` (preserving its undo/redo stack and caret) held by the view layer keyed
by document view model; activating a tab swaps `Editor.Document`, syncs the view
model's `Text` mirror (the existing two-way sync pattern from `EditorView.xaml.cs`,
with the same re-entrancy guard), and restores caret, selection and scroll. Switching away first
pushes the control's current text back into the outgoing view model.

> Implementation risk to spike first (§14): AvalonEdit document swapping, per-document
> undo survival, and find/replace operating on the *active* document only. The view
> model layer must not reference AvalonEdit types (keep the string-mirror pattern).

### 7.4 Save and save-as

- **Save** (Ctrl+S, Quick Action, status-bar click is *not* required): if the document
  has an identity on the current session+server, write with
  `EditorFileCommand(Write, "/" + Path, Text, ExpectedServerId, ExpectedModifiedAt)`.
  On success: mark only `contentSnapshot` as saved. If the buffer changed while the write was pending, the newer content remains dirty. Update `OpenedModifiedAt`, status shows
  `Saved: <name>`, Explorer refreshes the containing directory.
- **Save-as paths**: untitled documents, and documents whose origin session/server no
  longer matches the current one, cannot save in place (today's behaviour). Saving them
  requires a path. MVP provides an **inline save-as bar** in the editor view (path text
  box pre-filled with the current working directory + suggested name, Confirm/Cancel),
  not a new modal dialog service. The handler resolves the path against the working
  directory on the current server — exactly today's behaviour when `FilePath` is
  changed to a new path — and the document adopts the new identity on success.
  Parent directories are auto-created by the VFS on write.
- Saving a `.cs` document re-triggers RAM measurement (§10) and clears stale Problems
  from compile checks (§8.4) — measurement is on activation/save/run, never per keystroke.
  Saving a plain document (e.g. `.txt`) never triggers measurement or diagnostics (§7.7).

### 7.5 External changes and conflicts

The VFS lives on the game owner thread; terminal commands (`rm`, `mv`, `cat >` via
scripts, `scp`…) can change a file while it is open. Current per-tab semantics:

- Save is rejected by Core if the file changed or was deleted since open
  (`file-changed`), or the server/session changed (`server-changed`). The document
  keeps its buffer; the error is shown (dialog, as today) and recorded in Output.
- When the changed file is clean in the editor, the tab reloads the new on-disk
  content. When it is dirty, the editor asks whether to overwrite the unsaved buffer
  with the new content; declining keeps the edits and the "changed on disk" badge.
  Externally deleted files keep the badge and are not reloaded. There is no auto-merge.

### 7.6 Empty state

With no tabs open: editor area shows a centred hint ("Select a file in the Explorer,
or create a new one"), breadcrumb shows only the hostname root, File Info shows
placeholders, Run/Save disable, status bar shows hostname + `No file open`.
Explorer stays fully usable.

### 7.7 Document kind: script vs plain

Every document has a kind derived from its path extension
(case-insensitive `.cs`/`.cx` check; path identity itself stays case-sensitive):

| | Script document (`.cs`/`.cx`) | Plain document (everything else, incl. `.txt`) |
|---|---|---|
| Editing, dirty, save/save-as, find/replace, undo | ✔ | ✔ identical |
| Syntax highlighting | C# | Plain (no definition) for `.txt`/unknown; AvalonEdit built-ins may be used for `.json`/`.md` (§8.7) |
| RAM measurement (*Script Memory*) | ✔ (§8.3) | Never measured — shows `—` |
| Problems/diagnostics | From its own last measure/run | Always empty — opening/activating/saving never compiles |
| Run Script | ✔ save-then-run (§10) | Disabled with tooltip (§8.3) |

- **Untitled tabs are plain** until first save; save-as to a `.cs` path makes the
  document a script (and triggers measurement), save-as to `.txt` keeps it plain.
  Kind is re-derived on every save-as.
- The split is an editor-tooling gate only. The scripting host itself does not check
  extensions (terminal `run notes.txt` would attempt to compile it as C#); that
  existing terminal behaviour is unchanged and out of scope.
- `.txt` in particular must never surface compile warnings, RAM values or a runnable
  state in the editor.

## 8. Regions in detail

### 8.1 Header row

- Left: home icon + `Workspace` (button → back to Workspace page) + `>` + `Editor`
  (current, accent-underlined like the mockup).
- Right: **RAM pill** — chip icon + `RAM: used / total GB (pct%)` + mini progress bar
  for the connected server (§10). Display only: it carries the same numbers in a
  tooltip and is **not clickable** in MVP (no button behaviour).
- `?` help button: opens an information dialog (`IUserDialogService`) listing the
  editor's shortcuts and the save-before-run/RAM rules.
- Gear button: navigates to Settings.

### 8.2 Explorer (left column, upper)

- Header: `Explorer` title + refresh button (re-queries the root and all currently
  expanded directories, preserving expansion/selection; also run after save, terminal
  file commands are *not* auto-detected in MVP — refresh button + activation refresh).
- Root node labelled with the connected server's hostname (`GetServerDetailsQuery` /
  profile), children = root listing. Directories lazy-load one level per expansion via
  `GetDirectoryListingQuery(serverId, dir)` — no recursive walk; expansion is bounded
  by what the player opens (VFS depth ≤ 8 keeps this finite).
- `GetDirectoryListingQuery` returns `DirectoryListingView` entries sorted
  directories-first then name; reuse that ordering.
- Icons: folder (open/closed), and per-extension file badges: `CS` (`.cs`),
  `TXT` (`.txt`), `MD` (`.md`), `{}` (`.json`), generic page otherwise. Badges are
  styled `TextBlock`s in a small coloured chip — no emoji, no image assets needed.
- Selection: the active document's file is highlighted; selecting a file opens or
  activates its tab; selecting a directory just expands/collapses.
- Re-rooting: on `PlayerLocationChangedEvent`, session replacement, or activation,
  Explorer re-queries the current server; open tabs keep their buffers/identities
  (§7.5) but may become save-as-only.
- MVP has **no** create/delete/rename context menu (terminal `mkdir/rm/mv/cp` remain
  the way; refresh shows results). `+`-tab → untitled → save-as is the create flow.

### 8.3 Right panel — RAM and Quick Actions

- **RAM Usage** block (connected server; same host the RAM pill summarises):
  - `used / total GB` (one decimal like the mockup, but values from
    `ServerDetailsView.RamGb` and `IScriptLauncher.GetUsedRam(serverId)`),
  - big percentage, progress bar (accent = used portion),
  - *Script Memory*: measured RAM cost of the active `.cs`/ `.cx` document's
    **current in-memory buffer**, including unsaved edits
    (`IScriptLauncher.MeasureRamAsync(hostname, path, sourceText)` → `RamCost` GB
    per thread; MVP runs with 1 thread so the displayed number is the reservation for
    one run). Info tooltip: "Static cost incl. 1.6 GB base and `#include`d files;
    measured from the current editor buffer." For plain documents (incl. `.txt`) and
    untitled tabs show `—` with tooltip "Not a script"; measurement failures show
    `—` with the failure reason in the tooltip and Output. The buffer text is the
    primary source for the active file; `#include` dependencies continue to resolve
    from that document's origin-server VFS.
  - Refresh triggers: page activation, script-document activation, after save, after
    Run/Stop transitions, and on `ProcessStarted/Completed/Failed/Terminated`
    launcher events. Text edits schedule a debounced measurement (approximately
    300 ms after the most recent edit); do not analyse on every keystroke. A new edit,
    document activation, or newer measurement invalidates any in-flight result so
    stale analysis cannot replace the result for newer buffer content. Editing the
    buffer immediately invalidates diagnostics from the previous source snapshot;
    results and diagnostics belong to the document and are only projected while it is active.
    `ProcessTerminated` is raised only after execution and cancellation cleanup have
    finished, so RAM refreshes observe released reservations. Plain documents never
    trigger a measurement. No polling timer (per `WPF_CONVENTIONS.md`);
    `ProcessOutput` alone does not refresh numbers.
- **Quick Actions**:
  - **Run Script** (script documents only): save-then-run (§10). For plain documents
    (incl. `.txt`) and untitled tabs the button is **disabled with the tooltip
    "Only .cs/.cx scripts can be run"** — visible but inert, so layout does not jump
    between tabs. While a process launched from this tab is running, the button
    becomes **Stop Script** (`IScriptLauncher.Kill(pid)`).
  - **Save File**: §7.4 (save-as bar if needed). Disabled when clean and identified.

### 8.4 Bottom panel — Problems / Output

Tabs span centre+right columns under the editor. A `GridSplitter` separates editor and
panel; the panel collapse chevron (`⌃`) toggles it to a slim tab strip. The panel
toolbar has: collapse toggle (real), and **clear** for the Output log. The mockup's
`+` (new terminal), split (`⌵`), *Terminal* and *Debug Console* tabs are **not** in
MVP: no terminal is hosted in the editor (it stays in the Workspace) and there is no
debugger. MVP default tab = Problems; a failed compile/run switches to Problems (§10).

- **Problems** (badge = active document's error+warning count): diagnostics are stored
  **per document** (§7.2) — each script document keeps the diagnostics from its own
  last RAM measurement / run attempt, and the tab projects the *active* document's
  list. Switching from a broken `.cs` to a `.txt` therefore shows `No problems`
  (badge 0); switching back restores the `.cs` errors. Plain documents never acquire
  diagnostics (§7.7). Entries are the structured `ScriptDiagnosticInfo` records from
  `ScriptStartResult.Diagnostics` / `ScriptRamResult.Diagnostics` (§11.1); entries
  whose file is the active (or another open) document navigate to that line when
  double-clicked (diagnostics from `#include`d files are stored under the including
  script).
- **Output**: editor-scoped log lines (opened/saved path+server, save-as, RAM measured,
  `Running <path> (PID n)`, run failures, stale-file conflicts). Separate from the
  terminal transcript; newest last, auto-scrolls when pinned to bottom. A script's own
  `Print` output is **not** duplicated here — it flows to the shared Workspace terminal
  transcript via the existing composition-root forwarding (§10).

### 8.5 File Info (left column, lower)

For the active document: **Name**, **Size** (**defined as the UTF-8 byte count of the
current buffer** — `Encoding.UTF8.GetByteCount(Text)` — formatted `B`/`KB`/`MB` like
the mockup's `1.2 KB`; it updates live as you type and, while dirty, reflects the
unsaved content; computed in Presentation since the VFS stores strings, not bytes),
**Modified** (VFS modified timestamp of the last
opened/saved content; while dirty, append "· unsaved changes"), **Path**
(`/` + canonical path), plus **Server** (hostname — needed since Explorer root and
document origin can differ after a server switch). Untitled: name `Untitled`,
size of buffer, Modified from last save = `— (unsaved)`, Path = `—`, Server = current.

### 8.6 Breadcrumbs (above the editor surface)

`⌂ <hostname> > <folder> > … > <file>` for the active document, segments derived from
the canonical path (not the working directory, not the typed path). Clicking a folder
segment expands/selects it in the Explorer (does not `cd` — the game working directory
belongs to the terminal). Untitled/none: hostname only.

### 8.7 Editor surface

- AvalonEdit `TextEditor`: line numbers, current-line highlight, matching existing
  theme brushes (`EditorBackgroundBrush`, `Editor*Brush` syntax colours, selection,
  caret) via the existing `ThemeHighlightingColorizer` approach.
- Syntax highlighting by extension: `.cs` → C# (existing); `.json`, `.md`, `.xml` →
  AvalonEdit built-in definitions where available; `.txt` and unknown extensions →
  **plain, no highlighting definition** (today's view forces C# on every file — the
  new surface must not). Language name for the status bar comes from the same
  mapping (`C#`, `Plain Text`, …).
- Find/Replace: relocate today's row into a **find panel** docked at the top-right of
  the editor surface (VS Code-style), toggled by Ctrl+F (find) / Ctrl+H (replace),
  Esc closes it and returns focus to the editor. Behaviour (next/previous wrap,
  replace one/all, match-case, status text) carries over from `EditorView.xaml.cs`,
  scoped to the active document.
- Undo/redo: native AvalonEdit per-`TextDocument` stacks (§7.3); Ctrl+Z/Ctrl+Y keep
  working per tab. The old VM-level `UndoRequested` events are replaced by the view
  consulting/updating document view models directly.
- Indentation: AvalonEdit defaults. Indent size is not shown in the status bar
  (§8.8); no tab-conversion features in MVP.

### 8.8 Status bar

Full-width row under everything:

- Left: server icon + connected **hostname**; save state — `✓ Saved: <file name>` when
  the active document is clean and identified, `● Unsaved changes` when dirty,
  `No file open` in the empty state.
- Right (active document): `Ln <n>, Col <c>` (live from AvalonEdit caret, pushed to the
  view model like today's `UpdateUndoState`) and language (`C#`, `JSON`, `Markdown`,
  `Plain Text`).
  **Trimmed to known values only** (v0.3 decision): no `Spaces:`, `UTF-8` or `LF`
  items — the VFS stores .NET strings, so encoding/line-ending/indent-size would be
  fixed display values, not detections. If real detection ever exists, items can be
  added back then.

## 9. Find/replace and keyboard shortcuts (summary)

| Shortcut | Action |
|---|---|
| Ctrl+S | Save active document (§7.4) |
| Ctrl+F / Ctrl+H | Open find / find+replace panel on active document |
| Esc | Close find panel (focus back to editor) |
| Ctrl+Z / Ctrl+Y | Undo / redo in active document (AvalonEdit native) |
| Ctrl+W | Close active tab (dirty → confirm) |
| Ctrl+B | Debug drawer toggle — only if the editor page exposes `Debug` like Workspace does (shell binding targets `Current.Debug…`); otherwise the binding must be made safe. Decide during implementation; do not leave a broken binding path. |
| Ctrl+P | Shell pause (existing shell-level binding, unchanged; **not** a quick-open palette — that is out of scope) |

## 10. Run Script and RAM semantics (normative)

1. Preconditions, checked in order, each failure written to Output (+Problems for
   compile diagnostics) and shown via the existing error dialog only for save failures:
   active document exists and **is a script document** (`.cs`, §7.7 — plain documents
   cannot reach this command; their Run button is disabled); the document belongs to
   the current game session (a document retained across session replacement must be
   saved into the current game before it can be measured or run); save succeeds (dirty →
   save first; untitled → save-as flow must complete first, otherwise abort); the
   document's origin server is the script host.
2. Launch: `IScriptLauncher.StartAsync(document.Hostname, document.Path, args, threads)` using the document's picker values (default 1 thread, no args).
   The launcher enforces the existing game rules (host discovered + rooted, static RAM
   cost × threads fits free RAM, compile + security/RAM analysis, `#include`
   resolution). The editor adds no parallel validation.
3. Results: success → Output `Running <path> (PID n)`; the process's own `Print`
   output flows to the shared Workspace terminal transcript via the existing
   composition-root forwarding (the editor hosts no terminal, §8.4); RAM panel
   refreshes, Run becomes Stop for that PID. Failure → `FailureMessage` to Output,
   `Diagnostics` stored on the document's Problems (§8.4) and panel switches to
   Problems, RAM panel refreshes (no reservation was made).
4. Completion/failure of any launched process (`ProcessCompleted`/`ProcessFailed`)
   refreshes the RAM panel and, if it was launched from the active tab, restores the
   Run button. Process output itself is *not* duplicated into Output — it belongs to
   the shared terminal transcript (single source of truth, as today).
5. RAM numbers always mean the same thing as terminal `free`/`mem`:
   total = server `RamGb`; used = sum of live reservations; script cost = static
   analysis of the active buffer for the document's primary file (1.6 GB base +
   distinct API costs, `#include`s counted from the origin-server VFS). The editor
   must never invent its own accounting. Measurement is advisory per-thread cost;
   Run still saves first and the launcher independently validates/compiles the saved
   VFS file before creating a process.

## 11. Core/Domain impact

**MVP: none.** Everything above is achievable with existing contracts:

- Queries: `GetPlayerProfileQuery`, `GetDirectoryListingQuery`,
  `GetFileContentQuery`, `GetServerDetailsQuery` via `IGameSession.Queries`.
- Command: `EditorFileCommand` (Read is unused today — open goes through the query;
  keep it that way) via `IGame.SubmitAsync` as `Actor.Ui`.
- Events: `PlayerLocationChangedEvent`, `WorkingDirectoryChangedEvent` (working
  directory only matters for relative save-as/open resolution and the terminal prompt),
  and `FileChangedEvent` (added with follow-on 2).
- Ports: `IScriptLauncher` (all members already exist), `IUserDialogService`,
  `INavigationService`, and the terminal's `EditorOpenRequested` presentation event
  (raised by the Workspace-hosted `TerminalViewModel`; the editor hosts no terminal).

Follow-ons — **all implemented after Phases 1–3** (this section records scope; the
MVP statement above remains historical):

1. **Structured diagnostics — implemented.** `ScriptDiagnosticInfo` (id, message,
   severity, file, line/column, end position) on `ScriptStartResult`/`ScriptRamResult`;
   `ScriptService` maps compiler diagnostics at the boundary (warnings included on
   success). Problems entries are built from the typed records; `ToString()` preserves
   the terminal text format.
2. **VFS change events — implemented.** `FileChangedEvent` is published from the Domain
   VFS `Changed` notifications, coalesced per path per tick. The editor auto-refreshes
   the Explorer for the browsed server. Because the editor's own saves (and
   create-on-open) publish the same notification, a created/changed event is only
   treated as an external change when the on-disk content has actually diverged from
   the tab's last opened/saved snapshot — the editor re-reads the file and adopts its
   timestamp when the content matches instead of trusting the event alone. When the
   content diverged, a clean tab reloads the new content immediately; a dirty tab asks
   whether to overwrite the unsaved buffer with the new content, and declining keeps
   the edits and badges the tab "changed on disk" (`IsChangedExternally`, cleared on
   reload/save; the tab tooltip explains the badge). Deletions badge immediately and
   are not reloaded; saves remain guarded by the Core timestamp check.
3. **Origin-server document references — implemented (revised model).** The Explorer
   only ever shows the connected server — there is no server picker. Every open
   document instead keeps a reference to the server it belongs to (its origin):
   tab headers read `<server>:<filename>`, saves go back to the origin server via
   `EditorFileCommand.TargetServerId` (discovered servers only, root-relative paths)
   even after the player connects elsewhere, and save-as still targets the connected
   server. A document opened on server A therefore survives `connect B` as an
   A-document, visibly labelled as such.
4. **Threads/args picker — implemented.** Per-document `RunThreads` (clamped ≥ 1) and
   `RunArgsText` (whitespace-split) in Quick Actions, passed to `StartAsync`.

No save-format, content-schema or project-reference changes. No new project.

## 12. Presentation structure (indicative)

Following `WPF_CONVENTIONS.md` (feature folders `Views/Editor`, `ViewModels/Editor`,
implicit data templates, CommunityToolkit.Mvvm):

```text
ViewModels/Editor/
  EditorWorkspaceViewModel.cs   Shell page root: documents, active doc, commands,
                                RAM panel state, bottom-panel state, navigation.
  EditorDocumentViewModel.cs    One tab (§7.2); dirty/save logic migrated from the
                                old EditorViewModel.
  ExplorerViewModel.cs          Lazy tree (§8.2): root, expanded dirs, selection,
                                refresh. Node VM: ExplorerNodeViewModel (name, path,
                                isDir, children loaded flag, extension badge kind).
  (RAM/Problems/Output state may live on EditorWorkspaceViewModel or small child
   VMs — split only if it earns its keep.)
Views/Editor/
  EditorWorkspaceView.xaml(.cs) Header, column layout, splitter, status bar;
                                hosts ExplorerView, EditorSurface, right panel,
                                bottom panel, FileInfo via child VMs/templates.
  ExplorerView.xaml             TreeView bound to ExplorerViewModel.
  EditorSurfaceView.xaml(.cs)   The single AvalonEdit host (§7.3, §8.7): document
                                swapping, caret→VM reporting, find panel, theming.
  (No terminal view is hosted; the Workspace TerminalView is untouched.)
```

Composition changes in `App.xaml.cs`: register `EditorWorkspaceViewModel` as a
singleton; remove `EditorViewModel` transient registration once migrated. The
`edit`-open-request subscription moves from `WorkspaceViewModel` to the editor page
VM (§5.2). `TerminalViewModel` remains the singleton it already is.

## 13. Theming and visual rules

- **Theme-aware, not hard-coded neon.** All brushes via `DynamicResource` using the
  existing theme keys (`PanelBackgroundBrush`, `PanelBorderBrush`, `AccentBrush`,
  `Editor*Brush`, `WarningBrush`, `DangerBrush`, …). The mockup's green-on-black is
  the Dark theme's job — Light theme must remain legible; verify both.
- Reuse existing panel/border styles (`PanelBorderStyle` etc.) rather than inventing
  editor-only chrome; rounded corners from the mockup come from those styles.
- Icons: MahApps Lucide (`PackIconLucide`, already referenced) — House, Play, Save,
  FolderOpen, RefreshCw, Plus, X, ChevronDown/Up, Trash2, Settings,
  CircleQuestionMark, Cpu, Info, Server, File/Folder etc. **Verify exact `Kind`
  names against the shipped enum/glyph data**: this MahApps version has no
  `CircleHelp` (it silently renders blank for unknown kinds — caught in Phase 1
  review; the correct name is `CircleQuestionMark`).
  Extension badges (`CS`, `{}`) are text chips, not icons.
- Typography: existing theme text styles; editor surface keeps Consolas 13 (today's
  AvalonEdit setting) unless implementation finds a theme font token to reuse.

## 14. Implementation phases

Each phase ends with the full checks from `DEVELOPMENT.md` (restore/build/test/format)
and a diff review. No phase changes Core/Domain contracts.

**Phase 0 — this spec.** Iterate until agreed. Recommended pre-coding spike
(time-boxed, throwaway): AvalonEdit multi-document swapping per §7.3 proving per-tab
undo + caret restore + find on the active document. If the spike fails, §7.3 is
redesigned before Phase 1.
**Spike outcome (2026-12-12, throwaway WPF harness, AvalonEdit 6.3.1.120): PASS.**
One `TextEditor` swapping `TextDocument`s preserves each document's undo/redo stack
across swaps (undo in B does not touch A and vice versa), manual caret restore works,
`GetLocation(offset)` gives correct line/column, and assigning `SyntaxHighlighting`
per document (including `null` for plain) works. §7.3 stands as written.

**Phase 1 — shell page, Explorer, tabs, save.**
Header (back/help/settings; RAM pill can land in Phase 2), Explorer (§8.2), tabs +
empty state (§7), editor surface with C# highlighting + find panel (§8.7), save/save-as
with existing guards (§7.4–7.5), breadcrumbs/File Info/status bar (§8.5–8.8, Ln/Col),
entry points (§5.2), guarded application close (§5.4), remove old Workspace editor
page. The bottom panel lands in Phase 2 — Phase 1 is not "done" until the old page is
gone and terminal `edit` opens the new page.

**Phase 2 — RAM, Quick Actions, bottom panel.**
Right RAM panel + pill (§8.3, §10), Run/Stop, Problems (per-document) + Output tabs,
panel splitter/collapse/clear (§8.4).

**Phase 3 — polish.**
Help dialog content finalised, shortcut audit (§9), both themes verified, minor
layout tuning against the mockup.
**Outcome (2026-12-13):** help text finalised (shortcuts + run/RAM/plain-file rules);
shortcut audit — Ctrl+S/Ctrl+W now also handled in the editor surface itself so they
work when AvalonEdit has focus, Ctrl+B verified against the editor page's `Debug`
property, Ctrl+P unchanged at shell level; Dark and Light themes both verified
legible (Light in the real app, Dark in the real app workspace + editor view spike);
layout fixes — breadcrumb buttons use the navigation style (no all-caps rendering),
generic files get a file icon in the Explorer, and §13 records the verified Lucide
kind names for this MahApps version.

## 15. Testing and acceptance

Tests follow repo conventions (`Method_StateUnderTest_ExpectedBehavior`,
project-local `Infrastructure/`, deterministic fakes). Natural homes:
`NullByte.Presentation.Tests` (view models), reusing the `FakeGame`-style harness
pattern from the existing `EditorViewModelTests` (generalised to serve directory
listings and multiple files), plus a fake `IScriptLauncher`.

Key behaviours to cover:

- Document: dirty on edit, clean on restore-to-saved/saved; save-as adopts identity;
  saving an opened file sends canonical `/path` + expected server/timestamp.
- Editor workspace VM: open file → activate tab; opening same file twice → one tab; close
  active → neighbour activates; close dirty declined → tab stays.
- Guards: session change during open discards; save after server/session change is
  rejected in place and succeeds as save-as; stale timestamp save rejected, buffer kept.
- Explorer: lazy expansion queries one directory; refresh preserves expansion and
  selection; re-roots on location change.
- Run/RAM: current-buffer analysis uses unsaved source without writing it to the
  VFS; edit bursts debounce to one measurement; activating a script measures its
  current buffer immediately; saving and Run/Stop transitions refresh the estimate;
  stale asynchronous measurements cannot overwrite newer text/document results;
  editing invalidates diagnostics from the previous source snapshot; diagnostics
  belong to the measured document; measurement failure clears the
  numeric estimate and exposes diagnostics/reason; `#include` files resolve from
  the origin-server VFS. Dirty `.cs` → save command precedes `StartAsync` with
  the saved path; save failure → no launch; launch failure diagnostics land on the
  document's Problems; RAM panel numbers equal fake launcher/server values; Stop
  kills the launched PID.
- Plain documents: opening/activating/saving a `.txt` makes **zero** launcher calls
  (no measure, no start — assert on the fake); Run command is disabled for `.txt`
  and untitled tabs; Problems is empty for a `.txt` active document even after a
  `.cs` tab has diagnostics, and switching back restores them (per-document store);
  save-as untitled→`.txt` stays plain, untitled→`.cs`/`.CS` becomes a script and
  triggers measurement.
- Size: File Info size equals `Encoding.UTF8.GetByteCount` of the buffer and updates
  on edit (e.g. non-ASCII content counts multi-byte).
- Navigation: Workspace menu and terminal `edit` both land on the editor page with the
  file open; breadcrumb back returns to Workspace with tabs intact (singleton).
- Guarded close: with a dirty tab, the close confirmation is asked once (fake dialog);
  NO → close aborted, document still dirty/open; YES → close proceeds. With no dirty
  tabs the dialog is never asked.

**Acceptance criteria (player-visible):**

1. From the Workspace, *Editor* opens a full-window editor matching the mockup layout:
   Explorer, tabs+breadcrumbs, right RAM/Quick Actions, bottom panel, File Info,
   status bar.
2. `edit scripts/foo.cs` in the Workspace terminal opens that file in the editor
   (creating it empty if missing, as today).
3. Editing shows a dirty dot; Ctrl+S saves to the same VFS file the terminal `cat`
   shows; closing a dirty tab prompts.
4. Running a rooted server's script from Quick Actions prints its output to the
   Workspace terminal transcript, appears in `ps`, and moves the RAM numbers exactly
   as `free` reports.
5. A script with a compile error shows the diagnostic in Problems (count badge) and
   does not run; fixing + saving + running works from the editor alone.
6. `edit notes.txt` opens a plain document: editing/saving/find work normally, but
   Problems stays empty, Script Memory shows `—`, and Run Script is disabled — no
   compile warnings ever appear for it.
7. Switching server (terminal `connect`) re-roots the Explorer; previously opened tabs
   refuse in-place save to the old server and offer save-as instead.
8. Closing the app with a dirty tab prompts once; *No* keeps the app running with the
   buffer intact, *Yes* closes (shutdown autosave behaves as today).
9. Dark and Light themes both render legibly with live theme switching.

Manual verification: run the game (`dotnet run --project NullByte.Presentation`),
walk criteria 1–9, compare against the mockup side by side.

## 16. Resolved questions

All questions raised in earlier drafts are resolved (v0.2–v0.3):

- **Q1 — Debug Console tab:** omitted from the MVP bottom panel entirely — no
  debugging support. Revisit only with a real debug surface.
- **Q2 — Dirty tabs on application close:** **guarded-close prompt added** (§5.4) —
  ask once before closing; *No* aborts the close. Lands in Phase 1.
- **Q3 — Diagnostics format:** **string-parsing for MVP** (§8.4); structured
  diagnostics (§11 follow-on 1) only if parsing proves insufficient.
- **Q4 — Settings return path:** acceptable as-is — Settings' Back lands on
  Workspace; the editor is one menu click away (§5.4).
- **Q5 — New `.cs` template:** **empty** — no stub content, matching today's
  `edit` create-if-missing behaviour. Untitled tabs likewise start empty.
- **Q6 — RAM pill click:** **tooltip only** — display, not a button (§8.1).
- **Q7 — Status-bar honesty:** **trimmed to known values** — Ln/Col, language,
  save state, hostname only; no fixed `Spaces:`/`UTF-8`/`LF` display (§8.8).

---

*Approved specification v0.5. Promote implementation notes into `ARCHITECTURE.md`/`CODEBASE.md` when implementation lands.*
