# NullByte Built-in Editor — Specification

**Status:** Draft v0.4 for iteration — not yet implemented.

**Revision note (v0.4, 2026-12-12):** Clarifies document-host ownership, asynchronous stale-result protection, guarded shutdown sequencing, safe Save-as collision handling, script-process ownership, diagnostic presentation, Explorer refresh edge cases, keyboard focus, and subscription lifetimes. Adds corresponding acceptance tests and a Phase 0 spike checklist.

**Revision note (v0.3, 2026-12-12):** All former open questions resolved (§17):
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
WPF presentation sections), `WPF_CONVENTIONS.md`, `IMPLEMENTATION_PLAN.md` §M7.5,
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
   diagnostics) applies to `.cs` documents only (§7.7).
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
| D1 | **Adapt the mockup to C#.** The mockup's JavaScript (`init.js`, `console.log`) is illustrative only. | Scripts are `.cs`; highlighting, diagnostics, RAM measurement and Run use the existing Roslyn compiler, `#include` support, security/RAM analyzers and `ScriptApi` (`nb.HackAsync()`, `nb.Print(...)`, …). No new language runtime. Other text files (`.txt`, `.json`, `.md`, …) are editable as plain documents (§7.7). |
| D2 | **Shell-level full-window page.** The editor replaces the shell's `Current` view model (its own navigated page), instead of living inside the Workspace's `MainContent` column. | New top-level view model + view, registered in DI and `ViewTemplates.xaml`; entered from Workspace menu and terminal `edit`; breadcrumb `Workspace > Editor` goes back. |
| D3 | **Explorer scope: currently connected server only.** | Root is `/` on the player's current server; re-roots on `connect`/`home`/session change. Reuses `EditorFileCommand` (current-server only) unchanged. Cross-server editing is a future Core feature, not this one. |
| D4 | **Run = save, then run the file.** | Quick Action *Run Script* saves the active `.cs` document first (aborting if the save is rejected), then calls `IScriptLauncher.StartAsync(hostname, path, [], threads: 1)`. Output goes to the shared terminal transcript; diagnostics go to Problems. |
| D5 | **Multi-tab MVP.** | Multiple documents open simultaneously, each with its own AvalonEdit document (undo stack, caret). Not a single-document restyle. |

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
- The old Workspace editor page is removed: `WorkspaceMenuViewModel.ShowEditor` no
  longer raises an event consumed by `WorkspaceViewModel`; the Workspace menu's Editor
  entry navigates the shell (`INavigationService.NavigateTo<EditorWorkspaceViewModel>()`).
  `WorkspaceViewModel` loses its `editor` field and `ShowEditor()`.

### 5.2 Entry points

1. **Workspace menu → Editor**: shell navigation to the editor page.
2. **Terminal `edit <path>`**: unchanged command (`TerminalResult.OpenFileInEditor`);
   the presentation request is now satisfied by the editor page: resolve-or-create the
   file (existing `createIfMissing` semantics), open/activate its tab, and navigate to
   the editor page if not already there. Issued from the Workspace terminal (the
   editor hosts no terminal of its own).
   Implementation note: `TerminalViewModel.EditorOpenRequested` currently has exactly
   one subscriber (`WorkspaceViewModel`). The subscriber moves to the editor page view
   model (or the Workspace handler delegates to it); `INavigationService` keeps its
   parameterless `NavigateTo<T>()` — no navigation-parameter framework is introduced.
3. **Explorer click**: opens/activates the tab (§7).

### 5.3 Lifetime and state persistence

- The editor view model is an **application-lifetime singleton** (like
  `TerminalViewModel`/`StatsViewModel`), so open tabs, dirty buffers and Explorer
  expansion survive navigating Workspace → Editor → Settings → Editor within one
  application run. It is constructed once by DI. Subscription lifetimes are split by
  source: terminal editor-open requests are application-lifetime; game-session and
  game-event subscriptions are rebound when the active session changes; script-launcher
  subscriptions are application-lifetime only when the launcher itself is application-
  scoped. Every subscription is disposed at its owning boundary (session replacement or
  application shutdown), and callbacks must not retain an obsolete game/session.
- `ShellViewModel` currently disposes any `IDisposable` previous page on navigation.
  The editor page must be exempt from being disposed on navigate-away (singletons such
  as `TerminalViewModel` already rely on not being page-disposed). Whether this is
  achieved by the editor VM not implementing shell-page `IDisposable`, or by tightening
  `ShellViewModel`, is an implementation decision — but the behaviour (tabs survive
  navigation) is a requirement.
- Returning *Back* to the Workspace does not close documents or prompt; dirty tabs are
  simply still open when the player returns.

### 5.4 Leaving and closing

- **Back**: header breadcrumb `Workspace` (clickable) navigates to
  `WorkspaceViewModel`. Session/clock keep running; nothing is saved implicitly.
- **Settings gear**: navigates to `SettingsViewModel` (today Settings' back button
  always returns to Workspace; returning to the editor afterwards is one menu click —
  acceptable for MVP, see §17, Q4).
- **Application close with dirty tabs (guarded close)**: closing the window — by the
  title-bar button or by the terminal `exit` command, which funnels through the same
  path — while any tab is dirty first asks for confirmation ("Unsaved changes in
  N document(s) will be lost. Close anyway?", YES/NO via `IUserDialogService`).
  **NO** returns to idle, leaves the app fully operational and preserves all tabs/buffers;
  a later close retries the prompt. **YES** transitions to an approved state and
  continues the close exactly once. Use explicit `Idle`, `Confirming`, and `Approved`
  states: the initial WPF close request is cancelled while confirmation is awaited;
  concurrent window-close/terminal-exit requests are coalesced; final autosave and
  service disposal execute exactly once. Clean/no tabs proceed without a prompt.
  Keep the decision logic behind a testable close coordinator or equivalent service;
  `App.OnMainWindowClosing` remains the WPF integration point. This is new behaviour
  vs. the current editor, which closes silently.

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

- Each open file is a tab: extension icon/badge, file name, dirty indicator (dot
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

There is **one** `TextEditor` control in the view. A view-layer document host owns one
AvalonEdit `TextDocument` per open `EditorDocumentViewModel`, keyed by stable document
identity (not tab index). The host is the sole owner of these AvalonEdit objects;
ViewModels never reference AvalonEdit types. The ViewModel remains authoritative for
logical state (`Text`, saved-text snapshot, dirty state, path, caret line/column, scroll
position and find state). The host synchronizes edits to the active ViewModel using the
existing guarded string-mirror pattern from `EditorView.xaml.cs`. Activating a tab swaps
`Editor.Document`, then restores caret and scroll; switching away first flushes text
and view position to the outgoing ViewModel. Closing a document disposes its host entry
and undo history; navigating away does not. The host is disposed with the editor/
application. The mapping must not use tab indices.

> Implementation risk to spike first (§14): AvalonEdit document swapping, per-document
> undo survival, and find/replace operating on the *active* document only. The view
> model layer must not reference AvalonEdit types (keep the string-mirror pattern).

### 7.4 Save and save-as

- **Save** (Ctrl+S, Quick Action, status-bar click is *not* required): if the document
  has an identity on the current session+server, write with
  `EditorFileCommand(Write, "/" + Path, Text, ExpectedServerId, ExpectedModifiedAt)`.
  On success: update saved-text, `OpenedModifiedAt`, dirty=false, status shows
  `Saved: <name>`, Explorer refreshes the containing directory.
- **Save-as paths**: untitled documents, and documents whose origin session/server no
  longer matches the current one, cannot save in place (today's behaviour). Saving them
  requires a path. MVP provides an **inline save-as bar** in the editor view (path text
  box pre-filled with the current working directory + suggested name, Confirm/Cancel),
  not a new modal dialog service. Resolve the path against the working directory on
  the current server. Query the destination before writing; if it exists, require an
  explicit overwrite confirmation and retain its observed modified timestamp for the
  `ExpectedModifiedAt` guard. If it changes before writing, reject and preserve the
  buffer. If it did not exist at query time but exists at write time, reject rather
  than overwrite. The document adopts the new identity only after a successful write.
  Parent directories are auto-created by the VFS on write. Phase 0 must verify that
  `EditorFileCommand` can express safe create-only writes; if not, propose a narrow
  Core contract adjustment rather than bypassing conflict protection.
- Saving a `.cs` document re-triggers RAM measurement (§10) and clears stale Problems
  from compile checks (§8.4) — measurement is on activation/save/run, never per keystroke.
  Saving a plain document (e.g. `.txt`) never triggers measurement or diagnostics (§7.7).

### 7.5 External changes and conflicts

The VFS lives on the game owner thread; terminal commands (`rm`, `mv`, `cat >` via
scripts, `scp`…) can change a file while it is open. MVP semantics (today's, per tab):

- Save is rejected by Core if the file changed or was deleted since open
  (`file-changed`), or the server/session changed (`server-changed`). The document
  keeps its buffer; the error is shown (dialog, as today) and recorded in Output.
- Recovery offered from the error state: **Reopen** (discard buffer, reload from VFS)
  or **Save-as** (§7.4). No auto-merge, no overwrite-without-reload in MVP.
- Publishing a `GameEvent` for VFS changes so the Explorer can auto-refresh and tabs
  can show a "changed on disk" badge is a **future Core follow-on** (§11), not MVP.

### 7.6 Empty state

With no tabs open: editor area shows a centred hint ("Select a file in the Explorer,
or create a new one"), breadcrumb shows only the hostname root, File Info shows
placeholders, Run/Save disable, status bar shows hostname + `No file open`.
Explorer stays fully usable.

### 7.7 Document kind: script vs plain

Every document has a kind derived from its path extension
(case-insensitive `.cs` check; path identity itself stays case-sensitive):

| | Script document (`.cs`) | Plain document (everything else, incl. `.txt`) |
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
  - *Script Memory*: measured RAM cost of the active `.cs` document
    (`IScriptLauncher.MeasureRamAsync(hostname, path)` → `RamCost` GB per thread;
    MVP runs with 1 thread so the displayed number is the reservation for one run).
    Info tooltip: "Static cost incl. 1.6 GB base and `#include`d files; measured from
    the saved file." For plain documents (incl. `.txt`) and untitled tabs show `—`
    with tooltip "Not a script"; for dirty `.cs` documents show the last-saved
    measurement annotated "(saved version)"; measurement failures show `—` with the
    failure reason in the tooltip and Output.
  - Refresh triggers: page activation, script-document activation, after save, and on
    `ProcessStarted/Completed/Failed/Terminated` launcher events. Subscribe to
    `ProcessTerminated` for final process/RAM state; `ProcessCompleted` and
    `ProcessFailed` retain their existing semantic notifications. Plain documents never trigger
    a measurement. No polling timer (per `WPF_CONVENTIONS.md`); `ProcessOutput` alone
    does not refresh numbers.
- **Quick Actions**:
  - **Run Script** (script documents only): save-then-run (§10). For plain documents
    (incl. `.txt`) and untitled tabs the button is **disabled with the tooltip
    "Only .cs scripts can be run"** — visible but inert, so layout does not jump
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

- **Problems** (badge = active document's diagnostic count): diagnostics are stored
  **per document** (§7.2) — each script document keeps the diagnostics from its own
  last RAM measurement / run attempt, and the tab projects the *active* document's
  list. Switching from a broken `.cs` to a `.txt` therefore shows `No problems`
  (badge 0); switching back restores the `.cs` errors. Plain documents never acquire
  diagnostics (§7.7). MVP entries come from `ScriptStartResult.Diagnostics` /
  `ScriptRamResult.Diagnostics` (strings today — **string-parsing is the MVP approach**). Preserve messages verbatim;
  parse only the verified `file(line,col): …` location shape for navigation. Unrecognised
  strings remain plain, non-navigable rows. Do not infer severity unless the emitted
  format has a stable, verified severity marker; otherwise show a total count and
  neutral icons, not separate error/warning counts. Each new measurement/run attempt
  replaces the document's previous diagnostics set. Diagnostics from `#include`d
  files remain associated with the including script.
  Structured diagnostics (typed line/col/severity records over the `IScriptLauncher`
  port) are a follow-on (§11).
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
| Ctrl+W | Close active tab (dirty → confirm); never invoke window/application close. |
| Ctrl+B | Debug drawer toggle only on pages exposing the shell debug command; unbound/no-op on the editor page, with no missing `Current.Debug` binding. |
| Ctrl+P | Shell pause (existing shell-level binding, unchanged; **not** a quick-open palette — that is out of scope) |

## 10. Run Script and RAM semantics (normative)

1. Preconditions, checked in order, each failure written to Output (+Problems for
   compile diagnostics) and shown via the existing error dialog only for save failures:
   active document exists and **is a script document** (`.cs`, §7.7 — plain documents
   cannot reach this command; their Run button is disabled); save succeeds (dirty →
   save first; untitled → save-as flow must complete first, otherwise abort); server is
   the document's server (= current server by §7.4 rules for identified documents).
2. Launch: `IScriptLauncher.StartAsync(document.Hostname, document.Path, [], 1)`.
   The launcher enforces the existing game rules (host discovered + rooted, static RAM
   cost × threads fits free RAM, compile + security/RAM analysis, `#include`
   resolution). The editor adds no parallel validation.
3. Results: success → Output `Running <path> (PID n)`; the process's own `Print`
   output flows to the shared Workspace terminal transcript via the existing
   composition-root forwarding (the editor hosts no terminal, §8.4); RAM panel
   refreshes, Run becomes Stop for that PID. Failure → `FailureMessage` to Output,
   `Diagnostics` stored on the document's Problems (§8.4) and panel switches to
   Problems, RAM panel refreshes (no reservation was made).
4. Final termination of any launched process (`ProcessTerminated`) refreshes the RAM
   panel and, if it was launched from the active tab, restores the Run button. The
   event is raised only after execution and cancellation cleanup have finished and
   the process no longer reserves RAM. `ProcessCompleted` and `ProcessFailed` remain
   available for their existing consumers. Process output itself is *not* duplicated
   into Output — it belongs to the shared terminal transcript (single source of truth,
   as today).
5. RAM numbers always mean the same thing as terminal `free`/`mem`:
   total = server `RamGb`; used = sum of live reservations; script cost = static
   analysis of the saved file (1.6 GB base + distinct API costs, `#include`s counted).
   The editor must never invent its own accounting.

## 11. Core/Domain impact

**MVP: two narrow contract additions, both approved in Phase 0.** No save-format,
content-schema or project-reference changes are required.

- Queries: `GetPlayerProfileQuery`, `GetDirectoryListingQuery`,
  `GetFileContentQuery`, `GetServerDetailsQuery` via `IGameSession.Queries`.
- Command: `EditorFileCommand` (Read is unused today — open goes through the query;
  keep it that way) via `IGame.SubmitAsync` as `Actor.Ui`. Its `MustNotExist` expectation
  provides an atomic create-only write; `ExpectedModifiedAt` continues to guard
  confirmed overwrites of existing files. The two expectations are mutually exclusive.
- Events: `PlayerLocationChangedEvent`, `WorkingDirectoryChangedEvent` (working
  directory only matters for relative save-as/open resolution and the terminal prompt).
- Port: `IScriptLauncher` adds `ProcessTerminated`, raised after execution and
  cancellation cleanup complete for every terminal state, including killed processes.
  Existing `ProcessCompleted` and `ProcessFailed` notifications remain unchanged.
- Other ports: `IUserDialogService`, `INavigationService`, and the terminal's
  `EditorOpenRequested` presentation event (raised by the Workspace-hosted
  `TerminalViewModel`; the editor hosts no terminal).

Documented follow-ons (not MVP; each needs its own design note):

1. **Structured diagnostics** on `IScriptLauncher` results (typed records instead of
   strings) so Problems can navigate precisely and filter by file/severity.
2. **VFS change events** published as `GameEvent`s so Explorer/tabs can reflect
   terminal/script file changes without manual refresh, and tabs can badge
   "changed on disk".
3. **Cross-server editor files** (targeted editor command like scripts'
   `ServerFileCommand`) if editing non-connected servers is ever wanted.
4. Threads/args picker for Run (terminal `run -t n [args…]` parity).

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
- Icons: MahApps Lucide (`PackIconLucide`, already referenced) — Home, Play, Save,
  FolderOpen, RefreshCw, Plus, X, ChevronDown/Up, Trash2, Settings,
  CircleHelp, FileCode2/Folder etc. Verify exact `Kind` names at implementation time.
  Extension badges (`CS`, `{}`) are text chips, not icons.
- Typography: existing theme text styles; editor surface keeps Consolas 13 (today's
  AvalonEdit setting) unless implementation finds a theme font token to reuse.

## 14. Implementation phases

Each phase ends with the full checks from `DEVELOPMENT.md` (restore/build/test/format)
and a diff review. Phase 0 adds only the two approved contract changes described in
§11; subsequent editor phases must not expand Core/Domain scope.

**Phase 0 — specification and technical spike.** Resolve §16 and verify the two
approved contract additions: `EditorFileCommand.MustNotExist` for atomic create-only
writes and `IScriptLauncher.ProcessTerminated` for post-cleanup process lifecycle.
Run a time-boxed, throwaway WPF spike proving AvalonEdit multi-document swapping,
per-tab undo/redo, caret/scroll restoration, active-document find/replace, and
closed-document host disposal. The spike is not production code. If any remaining
required behaviour cannot be achieved, stop and propose the smallest additional
change for approval before proceeding.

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

## 15. Testing and acceptance

Tests follow repo conventions (`Method_StateUnderTest_ExpectedBehavior`,
project-local `Infrastructure/`, deterministic fakes). Natural homes:
`NullByte.Presentation.Tests` (view models), reusing the `FakeGame`-style harness
pattern from the existing `EditorViewModelTests` (generalised to serve directory
listings and multiple files), plus a fake `IScriptLauncher`.

Key behaviours to cover:

- AvalonEdit host: switching tabs preserves each document's undo/redo history, text, caret and scroll; closing a tab disposes only its host entry; navigation away/back retains open entries.
- Async stale-result protection: a RAM result for an inactive document cannot overwrite the active panel; older measurements cannot overwrite newer ones; directory results from an old session/server cannot repopulate Explorer.
- Save-as collision: existing destination requires confirmation; declining preserves buffer and destination; confirming writes only if the destination timestamp still matches; a destination created after the existence check is rejected by Core's `MustNotExist` guard.
- Script process lifecycle: one editor-launched process per document; Stop targets its PID; closing its tab does not kill it; killed-but-not-yet-unwound processes remain accounted for; `ProcessTerminated` arrives after cleanup and RAM release; switching servers does not mix RAM totals.
- Guarded close: concurrent close/exit requests while confirmation is pending produce one prompt and one shutdown; NO returns to idle; YES performs final autosave/disposal once.
- Diagnostics: preserve unknown strings; only verified location syntax is navigable; do not show severity counts unless severity is reliable; each new attempt replaces previous diagnostics.
- Explorer refresh: deleted directories disappear; deleted files clear Explorer selection but do not discard open buffers; stale listings from a previous server/session are ignored.
- Keyboard routing: Ctrl+S works from find/save-as focus; Ctrl+W closes a tab only; Escape closes find first; Ctrl+Z/Y target the active document; Ctrl+B is harmless/unbound on editor.
- Subscription lifetime: session replacement detaches old game-event subscriptions; shutdown disposes remaining subscriptions; obsolete-session callbacks cannot mutate current editor state.

- Document: dirty on edit, clean on restore-to-saved/saved; save-as adopts identity;
  saving an opened file sends canonical `/path` + expected server/timestamp.
- Editor workspace VM: open file → activate tab; opening same file twice → one tab; close
  active → neighbour activates; close dirty declined → tab stays.
- Guards: session change during open discards; save after server/session change is
  rejected in place and succeeds as save-as; stale timestamp save rejected, buffer kept.
- Explorer: lazy expansion queries one directory; refresh preserves expansion and
  selection; re-roots on location change.
- Run/RAM: dirty `.cs` → save command precedes `StartAsync` with the saved path;
  save failure → no launch; launch failure diagnostics land in the document's
  Problems; RAM panel numbers equal fake launcher/server values; Stop kills the
  launched PID.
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

## 16. Implementation clarifications (v0.4)

These rules close the implementation gaps identified during specification review.
They are normative for the MVP. If Phase 0 demonstrates that an existing contract
makes a required behaviour impossible, stop and propose a narrow revision before
implementation.

### 16.1 Asynchronous operation identity and stale results

- Every asynchronous operation captures the originating session identity, server ID
  (where applicable), document identity (where applicable), and a monotonically
  increasing operation version for its target.
- Apply a result only if its captured identities still match and its version is still
  the latest request for that target. A late RAM measurement must not replace the
  active document's display, nor may an older measurement replace a newer one for the
  same document.
- Explorer requests are keyed by session, server ID and canonical directory path.
  Results from a previous session/server or superseded refresh are discarded.
- Cancel superseded work when the API supports cancellation. Cancellation is an
  efficiency measure, not the correctness mechanism; identity/version checks remain
  mandatory. Marshal UI-bound updates to the WPF dispatcher. Stale failures must not
  show dialogs against a different active document.

### 16.2 Save-as destination collisions

- Save-as never silently overwrites an existing file. Query the destination; if it
  exists, require explicit confirmation and use its observed modified timestamp as
  `ExpectedModifiedAt` on write.
- If it changes before writing, reject and preserve the buffer. If it did not exist at
  query time but exists at write time, issue a create-only write with
  `MustNotExist: true`; Core rejects the collision on the game-owner thread rather
  than overwriting it.
- `MustNotExist` and `ExpectedModifiedAt` are mutually exclusive. Core rejects an
  invalid combination and rejects an existing destination with `file-already-exists`.
  Do not weaken conflict guards or rely on an unsafe Presentation-side check-then-write.

### 16.3 Script process ownership

- MVP permits at most one editor-launched live process per document identity. Track
  successful launches by PID, originating document identity and server identity.
- Stop calls `Kill` for that exact PID. A Kill request does not imply immediate process
  completion or RAM release; wait for `ProcessTerminated`, which is raised after the
  execution task and cancellation cleanup finish and the RAM reservation is released.
  `ProcessCompleted` and `ProcessFailed` remain available for their existing uses.
- Closing a tab does not kill its process. Retain process tracking until completion/
  failure so RAM and lifecycle updates remain correct.
- Server changes do not terminate processes. The RAM panel reports only the connected
  server, while the process map may contain processes on other servers.

### 16.4 Diagnostic presentation

- Preserve diagnostic strings verbatim. Only parse a location when it matches the
  verified compiler output format `file(line,col): ...`; all other messages remain
  plain rows.
- Do not infer severity unless the emitted format has a stable, verified marker.
  Otherwise show a total count and neutral icons, not separate severity counts.
- Each measurement/run attempt replaces the previous diagnostic set for that document.
  Plain documents always have no diagnostics.

### 16.5 Explorer refresh and keyboard focus

- Refresh removes deleted directory nodes and descendants. If a selected file has
  disappeared, clear its Explorer selection but preserve any open buffer and surface
  that its backing file is unavailable/stale. Discard superseded and old-session/server
  listing results (§16.1).
- Ctrl+S works while focus is in the find panel or Save-as bar. Ctrl+W closes the active
  tab only. Escape closes the find panel first and returns focus to the editor. Ctrl+Z/Y
  target the active AvalonEdit document. Ctrl+B is unbound/no-op on the editor page and
  must not resolve a missing shell `Current.Debug` binding.

### 16.6 Lifetime boundaries

- Application-lifetime: terminal editor-open request subscription and subscriptions to
  application-scoped launcher events.
- Session-lifetime: game-event subscriptions and session-specific observers; detach and
  replace them on session replacement.
- Document-lifetime: AvalonEdit host entry and undo history; dispose when its tab closes.
- Editor/application-lifetime: document collection and host manager; dispose remaining
  resources at application shutdown.
- No callback from an obsolete session may mutate current Explorer, document or RAM
  state. Event handlers must tolerate navigation away from the editor.

### 16.7 Guarded shutdown sequencing

- Close requests share one coordinator/state machine. Only one confirmation may be
  pending; additional close/exit requests are coalesced.
- A declined confirmation restores idle state without disposing services or changing
  document state.
- An accepted confirmation authorizes exactly one continuation of the close path.
  Final autosave and disposal execute once regardless of whether the request originated
  from the window or terminal `exit`.

## 17. Resolved questions

All questions raised in earlier drafts are resolved (v0.2–v0.4):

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

*End of draft v0.4. Iterate by editing this file; promote agreed decisions into
`DECISIONS.md` and implementation notes into `ARCHITECTURE.md`/`CODEBASE.md` when
implementation lands.*
