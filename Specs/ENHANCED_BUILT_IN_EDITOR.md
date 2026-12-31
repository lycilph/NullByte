# Enhanced Full-Page Built-in Editor

> **Historical:** Retained for design history only. This file is not an active specification; current behavior is documented in `Docs/`.

**Status:** Historical — implemented
**Owning areas:** `NullByte.Presentation` (editor page), `NullByte.Core` (file metadata and guarded writes), `NullByte.Scripting` (language assistance)
**Supersedes:** The reduced Editor scope in `Specs/ENHANCED_REMAINING_PAGES.md` §5.9 and AC-14. The other pages in that specification are unaffected.

## 1. Context and problem

The legacy `v0.8.5` game had a built-in editor as a full-window shell page. It browsed the connected server, edited multiple virtual files in tabs, saved and run scripts, measured RAM, showed compile problems and editor output, and provided Roslyn completion, hover, signature help and definitions. Its later revisions added automatic refresh from file events, saving documents back to their origin server, run arguments and thread counts, and RAM measurement of unsaved buffers.

The rewrite has no editor page. Terminal file commands are restored, and the scripting runtime can compile, measure and run scripts, but players can only create and change files through terminal commands. The earlier remaining-pages draft proposed a deliberately reduced Editor page without RAM, diagnostics, output, threads/args or language assistance. That draft no longer represents the requested parity or uses the capabilities restored in the rewrite.

This feature restores the legacy editor's user-visible capabilities in the Enhanced interface. It remains a gameplay surface over each server's virtual filesystem, not a second storage model and never accesses the host filesystem.

## 2. Goals and non-goals

### Goals

- Provide the built-in editor as an exclusive, full-shell Enhanced destination that occupies the area beneath the window title bar, including the space normally used by the left rail, centre page and right Overview panel.
- Restore the legacy editor's browsing, multi-tab editing, saving, conflict handling, run controls, RAM display, Problems/Output panels, file information and Roslyn language assistance.
- Preserve open documents across page changes and keep unsaved work when the game runtime is replaced.
- Use the existing Core file commands, script runtime and Enhanced theme; add only the file guarantees and language-service boundary the editor genuinely needs.

### Non-goals

- The separate F2 content editor, or editing authored JSON content.
- Split editor panes, debugger/Debug Console, breakpoints, an editor-hosted terminal, git integration, host-folder import/export or a quick-open palette.
- Editing a server through a server picker in the Explorer. The Explorer always shows the current server; open documents retain their own origin server.
- Code actions, document formatting, rename, symbol search or workspace-wide refactoring beyond completion, hover, signature help and definitions.
- Persisting open tabs, buffers, caret positions or run pickers across application restarts or save snapshots.
- Adding the editor to the Classic shell.

## 3. Placement, entry and lifecycle

### 3.1 Full-shell destination

- The editor is a destination of the Enhanced shell, not a centre page inside the normal three-column layout. While it is active it replaces the rail, centre page and Overview panel beneath the title bar; the window title bar remains unchanged.
- The editor owns an in-page header, Explorer and File Info column, tab/editor centre, RAM/Quick Actions column, bottom Problems/Output panel and status bar. The shell's debug drawer, startup overlay, global shortcuts and application-close path remain owned by the window.
- The editor returns to the ordinary Enhanced page that was selected when it opened, with that page's state intact. It does not become a fifth selected rail destination.

### 3.2 Entry and exit

- The Enhanced left rail has an always-visible **Editor** action. Opening it enters the full-shell editor and records the current ordinary page as the return target.
- In the Enhanced interface, terminal `edit <path>` resolves the path against the current directory on the current server and opens it in a tab at that position. The command requires `files.manage` and is hidden and rejected in Classic, where no editor exists. An existing file is opened through a content query without emitting `FileRead`; a missing file is created empty through a guarded Core write and then opened, unless creation is rejected. `edit` is included in help ordering and virtual-path completion when available.
- The editor header's **Back** control returns to its recorded return target. The **Settings** control leaves the editor and selects the Settings page. The help control explains the editor's shortcuts and save-before-run/RAM rules.
- Leaving the editor does not save or close documents. Returning through the rail or terminal shows the same tabs, buffers, active tab, Explorer expansion and panel state.
- Switching to Classic or losing the Enhanced interface closes the editor visually and leaves its documents intact for the lifetime of the Enhanced shell. Returning to Enhanced starts on an ordinary page; opening the editor again restores its state.

### 3.3 Blocking and runtime replacement

- The editor follows focused-activity blocking. It cannot be entered while a focused activity blocks navigation. If blocking starts while the editor is open, the shell leaves the editor and shows Workspace/Terminal as it does for other pages; documents remain open and are restored when the editor is entered again.
- On a runtime replacement (load, new game or any session swap), every clean document closes. Every dirty document remains open as a detached document marked as belonging to the previous session. Its buffer remains editable in memory, but all filesystem interaction is limited to Save As into the current session; in-place Save, Run, RAM measurement, problems and language assistance are disabled. The Explorer re-roots to the new runtime's current server, and the editor reports the replacement in its Output/status. A replacement while the editor is open keeps it open with this state.
- A document never writes through a runtime that has been replaced, even if a save was already in flight or the new runtime happens to contain the same server and path.

### 3.4 Unsaved-work guard

- Closing a dirty tab requires an explicit discard/cancel confirmation. Cancelling keeps the tab and buffer; closing a clean tab is immediate. Closing a running script's tab does not kill its process.
- Closing the window, by the title-bar close control or terminal `exit`, checks for dirty documents in the Enhanced editor, including detached documents and documents while the editor is hidden. If any exist, an application confirmation asks whether to discard them and close. Cancel aborts the close before shutdown/autosave begins and leaves the game and buffers running; confirm proceeds through the existing orderly shutdown and autosave path.
- The confirmation is an application-facing Presentation abstraction so it is testable without WPF dialogs.

## 4. Layout and presentation

- Header: Back to the recorded return page, the current Editor location, current-server RAM pill (`used / total GB` with percentage bar), help and Settings.
- Left column: Explorer above File Info. Centre: tab strip, breadcrumbs and AvalonEdit surface, with a find/replace panel docked over the top-right of the editor. Right column: RAM Usage, Script Memory and Quick Actions. A collapsible Problems/Output panel spans the centre and right columns beneath the editor and has a draggable splitter. A full-width status bar sits below all columns.
- All views use the existing Enhanced theme dictionaries and `DynamicResource` brushes, including editor background, selection, caret and syntax colours. The layout remains usable at the 1200×800 minimum Enhanced window size. No editor view hard-codes a dark-only palette.
- The right Overview/Stats panel is intentionally absent in this destination. Server and player context needed by the editor comes from the header RAM pill, File Info and status bar.

## 5. Explorer, tabs and documents

### 5.1 Explorer

- The Explorer root is the current server's virtual root, labelled with its current hostname. Directories load one level at a time through directory-listing queries when expanded. Entries use Core's directories-first, ordinal-name order.
- Opening a file activates its existing tab or creates one through a content query. Selecting a directory expands or collapses it. The active document's file is highlighted when its origin server is the server currently shown.
- The tree refreshes on editor activation, after editor saves and on file-creation/modification/deletion events for its displayed server. Expanded directories and selection survive refresh where those paths still exist. A server current change, server rename or runtime replacement re-roots the tree without changing open documents.
- There are no create, delete or rename context menus. Terminal file commands remain authoritative for those operations; new untitled documents plus Save As are the editor's creation path.

### 5.2 Document identity and tabs

- A live document's identity is its runtime, stable `ServerId` and canonical root-relative path. Hostname is a mutable label and never identity. Opening the same identity twice activates the existing tab; Save As cannot adopt an identity already open in another tab.
- Tabs open in opening order. Identified tabs show `<hostname>:<filename>` using their origin server; untitled tabs show unique `Untitled`, `Untitled-1`, … labels. Untitled and dirty state are visible without relying on hover.
- Each tab owns its text, saved-content baseline, revision metadata, language/file kind, caret/selection, scroll position, Undo/Redo history, find state, run arguments/thread count and diagnostics. Switching tabs preserves all of these.
- A document kind is derived case-insensitively from its path: `.cs` and `.cx` are scripts; every other path is plain. Untitled documents are plain until first saved under a script path. Plain documents can be edited, saved, searched and closed, but never compiled, measured or run in the editor.

### 5.3 Editing surface and file information

- One AvalonEdit `TextEditor` host swaps per-document AvalonEdit documents, preserving independent Undo/Redo, caret, selection and scroll. View models hold no AvalonEdit or Roslyn types.
- `.cs`/`.cx` use C# highlighting. `.json`, `.md` and `.xml` use matching highlighting when available; `.txt` and unknown extensions use plain text. The status bar reports the matching language name.
- Find/replace is scoped to the active document: Ctrl+F/Ctrl+H open find/replace, F3/Shift+F3 navigate matches with wrapping, match-case is available, replace-current and replace-all operate on the active buffer, and Escape closes the panel and returns focus to the editor. Status text reports matches/replacements. Undo/redo and normal text-editing keys remain native AvalonEdit behaviour.
- Breadcrumbs show the active document's origin hostname and canonical path segments. Selecting a folder segment expands and reveals it in the Explorer when that server is displayed; it never changes the terminal working directory.
- File Info shows name, UTF-8 byte size of the current buffer (including unsaved edits), modified time from Core file metadata (with an unsaved indicator when dirty), root path and origin server. Untitled documents show their buffer size and no path.
- The status bar shows the current server, save state (`Saved: <name>`, `Unsaved changes`, detached or no file), active caret line/column and language.
- Existing shell shortcuts keep their meaning. Editor-local shortcuts include Ctrl+S (Save), Ctrl+W (close tab), Ctrl+F/Ctrl+H (find/replace), Ctrl+Space (completion) and F12 (definition); help lists the active set.

### 5.4 Save, Save As and conflicts

- **Save** writes the active buffer in place to its origin server through a guarded Core write, including when the player is connected to another server. It requires `files.manage`, a live runtime, an origin server that still exists and is discoverable, and a canonical identified path. If any condition is missing, in-place Save is disabled with an explanation and Save As remains available.
- The Core write checks the document's last known file version atomically on the game-owner loop before mutating. A missing/deleted or modified target rejects without writing and reports `file-changed`/`file-deleted`; the buffer remains dirty and their edits are never silently replaced. Saving the same text through the editor still advances the file version.
- On success, only the content snapshot actually written becomes the saved baseline. If the user edited while the write was pending, those newer edits remain dirty. The document adopts the returned content version and modification time. A successful save refreshes the containing Explorer directory and Output.
- **Save As** is available for untitled, detached and identified documents. Its inline path bar starts with the current working directory and suggested filename. A leading `/` resolves from the current server root; a relative path resolves against the current working directory on the current server. Successful Save As creates missing parent directories, replaces an existing target unless that identity is open in another tab, and then changes the document's runtime/server/path identity and re-derives its kind. A rejected Save As leaves the original identity and buffer unchanged.
- Save/Save As use the existing write gates and emit the normal file events. Rejections remain on the document/page status and Output; the buffer stays available for correction or Save As.

### 5.5 External changes

- All file mutations from any actor advance the file's version. Editor queries and guarded writes expose an opaque version plus a modification instant; versions are never reused in a runtime and a version from a replaced runtime never validates in the new runtime.
- When a file belonging to an open document changes externally, the editor re-reads it through a query. A clean document whose content changed reloads the new content and version immediately. If only the version/time changed and content still matches the saved baseline, the document adopts the new version without a visible text reload. The editor's own successful save never presents as an external conflict.
- A dirty document keeps its buffer when the file changes externally and shows a changed-on-disk state. The player can explicitly reload the external content (confirming loss of the buffer) or keep editing. Keeping the buffer leaves Save guarded; it does not clear the conflict or overwrite the file.
- An externally deleted document keeps its buffer and shows a deleted state. In-place Save stays guarded; the player can Save As. Changes to a closed file do not create a tab. Query and reload results that no longer match the document's content version, runtime or pending edit state are discarded.

## 6. RAM, Problems, Output and Run

### 6.1 RAM

- The header pill and RAM Usage panel show the current server's used RAM from Core and total RAM from server details. Used RAM includes live reservations, including killed processes awaiting cleanup; the editor does not maintain parallel accounting.
- Script Memory is the active script document's static per-thread cost measured by `ScriptRuntime` from its **current unsaved buffer** and the origin server's `#include` files. The tooltip states the 1.6 GB base, includes and current-buffer basis. Plain, untitled and detached documents show `—` with the reason.
- Edits schedule a short debounced measurement (about 300 ms) instead of compiling on every keystroke. Activation, explicit save, Run/Stop transitions, process lifecycle changes and relevant external include changes also refresh it. Any edit, tab switch, save-as, runtime replacement or newer measurement invalidates an older result. A failed measurement shows `—`, records its reason in Output, and never prevents editing or saving.

### 6.2 Problems and Output

- Problems belongs to each document and shows the structured diagnostics from that document's latest measurement or run attempt. Editing a document clears or replaces diagnostics produced from its previous source snapshot, so stale errors for old text are not shown as current. Plain and detached documents have no problems.
- Entries show severity, ID, message, file and line/column. Activating one opens the referenced server file when it belongs to the live origin server and moves to its range; included-file diagnostics therefore navigate to include files as well as the primary document.
- Output is an editor-scoped log for opening, saving, save failures, measurement failures, run starts/failures and external-change notices. It is clearable and newest-last. Script `Print` output and process notices continue to belong to the shared Terminal transcript and are not duplicated in Output.
- The bottom panel defaults to Problems, switches to Problems when a run/measurement compilation fails, has a live error/warning badge for the active document, can be collapsed to its tab strip and is resized by its splitter.

### 6.3 Run Script and Stop Script

- Run is available only for an active `.cs`/`.cx` document attached to the live runtime, with `scripts.execute` effective. Plain, untitled before Save As, detached and blocked documents keep Run disabled with a reason. The run picker stores a positive thread count (default 1) and whitespace-separated arguments per document.
- Run first captures one buffer snapshot. If it is dirty or untitled, the editor saves that snapshot (entering Save As when needed) and aborts if saving is cancelled or rejected or if the buffer changes during the save. It never runs newer unsaved text under an older successful save.
- After a successful save, Run starts the saved origin-server path through the shared `ScriptRuntime` with the document's arguments and thread count. Core/runtime remain responsible for root access, RAM capacity, compilation, security/RAM analysis and process creation; the editor adds no parallel validation.
- Success is logged with the process identity and PID, and the panel refreshes. The process's own output stays in the Workspace Terminal. Compilation/runtime failure reports its message and stores its diagnostics on the document. While a process launched from this tab is running, the action becomes **Stop Script** and kills that PID; completion, failure, cancellation or kill restores Run and refreshes RAM. A process launched elsewhere with the same path is not adopted by the tab.

## 7. Roslyn language assistance

- `NullByte.Scripting` exposes a presentation-neutral script language service for syntax completion, hover documentation, signature help and definitions. The service uses the same generated wrapper, allowed references, parse options and compilation options as script compilation, and maps positions and text changes between generated and player source. The generated wrapper is never visible or editable.
- Requests carry an immutable primary source buffer, document/file identity and version, character offset, and an immutable snapshot of resolved `#include` files. The service does not access `IGame`, Core, the virtual filesystem or the host filesystem. Presentation obtains include content through targeted content queries on the document's origin server.
- Presentation requests and applies services off the game loop and off the UI-blocking path. A result is accepted only when document id/version and include snapshot still match, the document/runtime is still live, and the request was not cancelled by another edit or tab switch. Include changes invalidate the snapshot. Late responses change no buffer or popup.
- Completion includes ScriptApi members, local symbols, keywords and types from includes. Member-access insertion and explicit invocation request completion; accepting an item applies its mapped text changes to the primary buffer as an undoable edit and places the caret at the mapped position. Hover shows browsable documentation, signature help follows the active call, and definition opens the resolved target file at its line/column when it exists on the same live origin server.
- The capability is limited to live `.cs`/`.cx` documents. Plain and detached documents get no popups. Roslyn types never cross into Presentation view models or views; Presentation consumes Scripting-owned request/result records. No language-service diagnostic pipeline is added—Problems continues to come from measurement/run compilation.

## 8. Architecture and ownership

### 8.1 Core file metadata and guarded writes

- Core remains the owner of files and their mutations. The filesystem records a runtime-only modification instant and opaque version for every file; every successful create, write, copy, move and delete path updates or removes them. Queries used by the editor return the version/time, and writes used by the editor return the resulting metadata.
- A root-relative write can target a `ServerId`, optionally create missing parents and carry an expected version. On the owner loop it validates capability, target resolution, path, parent rules and the expected version before mutating; missing or changed files reject without mutation. Existing terminal/script writes omit the expectation and keep their current overwrite behaviour.
- Versions are unique within a runtime and do not repeat; tokens established from a snapshot never validate after restore or session replacement. Modification instants come from an injectable time source so tests are deterministic. Neither versions nor modification instants enter save snapshots, so the snapshot shape/version does not change; restored files receive fresh runtime metadata.

### 8.2 Scripting services

- `ScriptRuntime` remains the single owner of compilation caches, measurement, launches, process handles and notifications. The editor uses the existing runtime supplied by composition for measurement, Run and Stop; it never creates a second runtime or sends Core process commands directly to bypass cancellation/cleanup.
- The language service is a separate `NullByte.Scripting` subsystem with public immutable requests/results. It reuses the compilation environment but has its own cancellation-safe workspace/cache lifecycle and does not acquire or mutate processes. Disposal cancels outstanding work; calls after disposal fail predictably.
- Runtime notifications needed by many consumers continue to arrive through Rx. The editor projects what it needs off the loop with its dispatcher and generation/runtime guards.

### 8.3 Presentation ownership

- The Enhanced shell owns one editor coordinator for its lifetime. It owns document state, Explorer state, selection, commands, status and lifetime subscriptions; views own AvalonEdit hosting, focus, shortcuts, popups, splitters and popup placement.
- The coordinator reads immutable game snapshots/queries, submits mutations/commands as `Actor.Ui` through `IGame`/`IGameSession`, and uses `ViewProjection`/dispatcher marshalling with `TryPost`-style disposal and generation guards. It never reads mutable game state from the UI thread.
- Active-document and shared state changes raise only through the coordinator. The shell exposes the full-shell destination state and Back/Settings operations; the terminal receives a small application-facing open-file request rather than referencing editor views.
- The editor is Enhanced-only. Its terminal command availability, rail action, blocking behaviour, close guard and interface fallback compose with the existing shell and interface-selection services rather than creating a second navigation model.

## 9. Dependencies and migration

- Add AvalonEdit `6.3.1.120` to `NullByte.Presentation`; `NullByte.Scripting` already references the Roslyn packages needed for language assistance. No other package, project or content-schema change is required.
- No save version bump or old-save compatibility is introduced. Existing file writes keep their signatures at the caller level where practical, or receive optional expectation/parent arguments with unchanged defaults.
- `Specs/ENHANCED_REMAINING_PAGES.md` retains the shared page/navigation plan for the other pages; its Editor section and Editor acceptance criterion are replaced by this specification.

## 10. Implementation phases

1. **Core file metadata and guarded writes.** Add runtime file versions/modification instants to all mutation paths, editor-oriented query metadata, targeted guarded writes with optional parent creation, and tests. Outcome: concurrent edits can be detected and rejected atomically, and cross-server origin saves have a correct Core contract.
2. **Full-shell editor and documents.** Add AvalonEdit, the shell destination, rail action, Enhanced-only terminal `edit`, close guard, AvalonEdit document swapping, Explorer, tabs, open/new, save/save-as, conflict handling, find/replace, breadcrumbs, File Info and status bar. Outcome: a usable parity editor with correct unsaved/lifecycle/conflict behaviour.
3. **RAM, Problems, Output and Run.** Wire measurement from unsaved buffers, the analysis panels, args/threads and Run/Stop through the shared script runtime and notifications. Outcome: editor analysis and execution match terminal/script semantics without a hosted terminal.
4. **Roslyn language assistance.** Port and adapt the legacy language service to the current compilation environment, expose its immutable contracts and wire completion, hover, signature help and definitions with snapshot/stale guards. Outcome: language help operates against unsaved source and includes while preserving the existing runtime boundary.
5. **Completion and verification.** Cover the remaining failure/lifecycle matrix, update owning living docs, run full restore/build/test/format checks and review the integrated shell.

## 11. Acceptance criteria

- **AC-01 (placement and entry):** The Enhanced rail Editor action and Enhanced-only terminal `edit` open the editor across the full shell content area beneath the title bar, hiding the rail, ordinary page and Overview panel. Back returns to the recorded page with its state; Settings leaves the editor with documents retained.
- **AC-02 (blocking/interface):** The editor cannot open during focused-activity blocking; blocking that starts while it is open returns to Workspace/Terminal without closing documents. Classic exposes no editor or `edit`; interface switching hides the editor and preserves its documents for the Enhanced shell's lifetime.
- **AC-03 (replacement/close guard):** Runtime replacement closes clean documents and turns dirty ones into detached Save-As-only documents; no in-flight save can target a replaced runtime. Application close prompts for any dirty live/detached/hidden document, cancels the entire shutdown on Cancel and proceeds normally on confirm. No editor state is restored after restarting the application.
- **AC-04 (Explorer and side effects):** Explorer lazily lists the current server, resolves hostname changes by server identity, refreshes from file events and never accesses the host filesystem. Opening through the Explorer or `edit` does not emit `FileRead`; missing-file `edit` creation is observable as a normal file creation and obeys `files.manage`.
- **AC-05 (tabs/editing):** Duplicate identities activate one tab; untitled labels are unique; tabs preserve text, independent undo/redo, caret, selection, scroll, find state and run settings. Plain and script kinds, highlighting and dirty/close confirmation follow extension and save-as changes.
- **AC-06 (save semantics):** Save targets the origin server by identity even while disconnected, requires `files.manage`, and rejects a stale/deleted version atomically with no mutation. Mid-save edits stay dirty. Save As resolves relative/root paths, creates missing parents, rejects an identity open elsewhere, overwrites an unowned target, and changes identity only after success.
- **AC-07 (external changes):** Clean documents reload changed content, adopt same-content version changes, and ignore their own save events. Dirty documents keep their buffer with a changed-on-disk/deleted state; explicit reload loses the buffer only after confirmation. Late reloads do not overwrite newer edits.
- **AC-08 (surface/info/find):** Find/replace is scoped to the active document and updates its undoable buffer; File Info byte size follows unsaved text; modified time/server/path come from Core/document identity; breadcrumbs reveal without changing the terminal working directory; caret line/column and language stay current.
- **AC-09 (RAM):** The panel reflects current-server Core usage and active-buffer measurement including includes and unsaved text; debounced edits invalidate stale results and plain/detached documents never measure. Process lifecycle changes refresh reservations without the editor inventing a second RAM model.
- **AC-10 (Problems/Output):** Diagnostics are stored and projected per document, clear when source or measurement changes, navigate including include files, and default/switch the panel correctly. Output is separate from the Terminal; script Print output appears only in the Terminal.
- **AC-11 (Run/Stop):** Run requires a live script document and `scripts.execute`, saves one captured snapshot first, aborts on cancellation/rejection/concurrent edit, and passes args/threads to the shared runtime. Success/failure updates Output/Problems/RAM; Stop kills only the tracked launched PID and completion restores Run.
- **AC-12 (language assistance):** Completion, hover, signature help and definitions use the unsaved primary buffer and include snapshot, map positions/changes through the generated wrapper, apply completions as undoable primary-buffer edits, open resolved virtual targets, and reject stale/cancelled results. Plain/detached documents receive none; Presentation compiles without Roslyn types in its view models/views.
- **AC-13 (Core file guarantees):** Every file mutation updates version/time, a version never validates after runtime replacement, guarded writes validate before mutation under concurrent requests, snapshots remain unchanged, and existing terminal/script file operations retain their overwrite semantics.
- **AC-14 (lifetime/regression):** Disposing the shell stops subscriptions/timers/requests and all late continuations do nothing. Existing Classic, Enhanced pages, terminal commands, script runtime, save/load, new-game and autosave behaviour remain unchanged except for the specified Enhanced `edit` command and close prompt.

## 12. Verification and documentation

- Core tests cover version/time updates across create/write/move/copy/delete/restore, stale/missing/current-version writes, parent creation, cross-server targeting, concurrency order and snapshot round-trips with fresh metadata.
- Scripting tests cover unsaved-source measurement/diagnostics and the language service's wrapper mapping, completion commit edits, hover, signature help, include definitions, cancellation, disposal and isolation from game/VFS state.
- Presentation tests use existing dispatcher/fake-game infrastructure plus shared editor fakes for documents, file versions, script runtime/process events, language requests and close confirmation. Cover Explorer refresh, tab identity/undo-state contract, save races, external changes/deletion, detached documents, blocking, close guards, RAM/Problems/Output freshness, Run preconditions/Stop and stale async results. View tests cover the presence/bindings of the full-shell layout and editor resources without launching the application.
- Run `dotnet test NullByte.Core.Tests`, `dotnet test NullByte.Scripting.Tests`, `dotnet test NullByte.Presentation.Tests`, then full `dotnet build NullByte.slnx`, `dotnet test NullByte.slnx` and `dotnet format NullByte.slnx --verify-no-changes --severity warn`.
- Update `Docs/WPF.md` with the full-shell editor, layout, views, shortcuts and lifecycle; `Docs/ARCHITECTURE.md` with Core file versions/guarded writes and the Scripting language-service boundary; and `Docs/GAMEPLAY.md` with Enhanced `edit`, editor file/save/run semantics and gating. Do not edit generated wiki output.

## 13. Risks and resolved decisions

- **Resolved — scope/layout:** The user requested full legacy parity and that the editor occupy the full shell content area. The reduced Editor scope in the remaining-pages draft is not the target.
- **Core metadata consistency:** Versions/timestamps must be updated by every file mutation path, including cross-server copy/move and restore, while snapshots stay backward-incompatible only if persisted. Runtime-only metadata avoids a save-format change but requires fresh-token handling after every replacement.
- **Multi-document AvalonEdit hosting:** Per-tab undo stacks and caret restoration depend on swapping AvalonEdit documents correctly. The legacy spike passed, but this must be revalidated against the current view stack before relying on it.
- **Full-shell navigation edges:** Hiding the normal rail makes Back, Settings, blocking, interface fallback and the close prompt the only exits. Their interaction with focused activity, hidden dirty buffers and existing shutdown/autosave ordering is the highest-risk shell behaviour.
- **Language-service cost:** Roslyn completion/signature requests and include snapshots can be frequent and expensive. Cancellation, debouncing, version guards and a single shared service/cache are required to avoid UI stalls and stale popups.
- **Conflict semantics:** Version guards must not turn the editor's own save into a false external conflict, and external same-content writes must still advance the version without replacing unsaved text. Correlating pending saves, events and reloads is critical to avoiding silent data loss.
