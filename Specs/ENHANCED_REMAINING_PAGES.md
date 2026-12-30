# Enhanced Shell Remaining Pages

**Status:** Draft — awaiting approval
**Editor supersession:** All Editor-specific scope, dependencies and acceptance criteria in this draft are superseded by `Specs/ENHANCED_BUILT_IN_EDITOR.md`; the remaining pages are unaffected.
**Activity pages supersession:** For Study, Training and Crime, `Specs/nullbyte-activity-pages-spec.md` is authoritative. It supersedes §5.3, §5.4, the "Start returns to Workspace" rule, AC-03, AC-08/AC-09 as they apply to those three pages, the "no Core changes" non-goal (`CrimeQueryResult.SuccessWeights`), and the generic shared-page/navigation framework (§3.1 descriptors and §4) as a prerequisite for those three pages. The other pages in this draft remain governed by this draft.
**Owning project:** `NullByte.Presentation`
**Scope:** Restore the ten pages missing compared with `v0.8.5` as first-class Enhanced shell pages on top of one shared Presentation page infrastructure, without changing Core gameplay, content, saves or the Classic shell.

## 1. Context and problem

The Enhanced shell currently has four destinations: `Workspace` (Terminal/Journal), `Botnet`, `Cloud servers` and `Settings`, plus the always-visible right `Overview` panel. Compared with `v0.8.5`, ten pages are missing:

| Old page | Purpose | Existing Core backing |
|---|---|---|
| SYSTEM | Pending/available/completed dialogue entries and conversation reader | `GetDialogueEntriesQuery`, `GetDialogueConversationQuery`, `CompleteDialogueEntryCommand`; currently only terminal `system` |
| Editor | Current-server Explorer and text/script editor | `GetDirectoryListingQuery`, `GetFileContentQuery`, `WriteFileCommand`; script start through existing `ScriptRunner` |
| Dark Web | Program marketplace | `GetProgramCatalogQuery`, `PurchaseProgramCommand` |
| Network Map | Discovered-server graph/list, inspector, filters, Connect | `GetNetworkOverviewQuery`, `GetServerDetailsQuery`, `ConnectCommand` |
| Work | Companies, careers, ranks, apply and work | `GetActivityCatalogQuery` companies, `ApplyForCompanyCommand`, `StartCompanyWorkCommand` |
| Study | University facilities and courses | `GetActivityCatalogQuery` facilities/courses, `StartStudyCommand` |
| Training | Gym facilities and courses, skill progress | `GetActivityCatalogQuery` facilities/courses, `StartTrainingCommand` |
| Crime | Crime risk/reward table and start | `GetActivityCatalogQuery` crimes, `StartCrimeCommand` |
| Factions | Faction list/standing, join and work kinds | `GetFactionsQuery`, `JoinFactionCommand`, `StartFactionWorkCommand` |
| Augmentations | Catalog, queue, installed, purchase and install/prestige | `GetAugmentationCatalogQuery`, `GetFactionsQuery`, `PurchaseAugmentationCommand`, `InstallAugmentationsCommand` |

Every page already has the commands, queries and gating it needs in Core. The missing work is Presentation-only, but adding ten pages with per-page copies of activation, query loading, stale-result handling, command status, catalog reconciliation and styling would multiply duplicated behavior. This spec defines the shared page infrastructure first and builds all pages on it.

## 2. Goals and non-goals

### Goals

- Make all ten missing pages reachable as centre pages in the Enhanced shell, preserving the capabilities they had in `v0.8.5` within the current rewrite's contracts and content.
- Introduce one shared page infrastructure for lifecycle, activation, projections, coalesced query loading, stale-result/runtime-replacement handling, command submission/status, catalog reconciliation, formatting and page styling.
- Extend left-rail navigation to all pages through data-driven descriptors rather than hard-coded per-page XAML and commands, with legacy unlock gating and focused-activity blocking.
- Keep existing Terminal/Journal/Botnet/Cloud servers/Settings/Overview behavior, the Classic shell and all Core behavior unchanged.
- Keep every page view model WPF-free, driven by immutable views/queries and typed commands as `Actor.Ui`, with no gameplay rules in Presentation.

### Non-goals

- Any change to Core commands, queries, events, views, content, balance, narrative, save snapshots or capability gates.
- Adding pages to the Classic shell.
- Changing terminal commands (terminal `system`, `programs`, `study`, `train`, `company`, `crime`, `factions`, `augmentations`, `install`, `run`, `write` remain the authoritative command interfaces).
- Reproducing the old full editor feature set: Roslyn completion/language service, `#include`, script RAM measurement/RAM pill, split panes, debug console, git-like features, in-editor terminal and editor-hosted output panel are out of scope. Script run output and compile errors stay in the Workspace terminal.
- Reproducing Network Map minimap, keyboard traversal, `NEW` markers or camera persistence; the graph/list/inspector/search/filter/sort/Connect behavior is in scope.
- Live per-tick reputation/favor ticking inside catalog rows (the existing focused activity panel remains the live activity display); catalog pages refresh on activation, after their actions and on relevant events.
- Persisting navigation selection, page drafts, open editor tabs or conversation paths across application restarts, saves or session replacement.
- New packages beyond AvalonEdit (editor) and Nodify (network map), and no changes to `Core`, `ScriptApi` or `Scripting` projects.

## 3. Navigation and access

### 3.1 Left rail

The Enhanced left rail keeps its current visual language (brand header, 220 px rail, single-selection tabs with accent bar/tint/icon/bold label, `LOCAL SESSION` footer, pinned `Settings`). Destinations are grouped into labelled rail sections, in this order:

1. **PRIMARY:** `Workspace`, `SYSTEM`, `Editor`
2. **NETWORK:** `Network Map`, `Dark Web`, `Botnet`, `Cloud servers`
3. **PROGRESSION:** `Work`, `Study`, `Training`, `Crime`, `Factions`, `Augmentations`
4. **Settings** pinned at the bottom above the footer

Group headings are hidden when a group contains no visible destinations (only possible for the two gated groups). The rail navigation area scrolls vertically when its content exceeds the available height; the brand, session footer and pinned Settings tab stay fixed. All destinations must be reachable without clipping at the minimum 1200×800 window size.

| Page | Rail label | Group | Visible when | Action gates inside page |
|---|---|---|---|---|
| Workspace | Workspace | PRIMARY | always | existing |
| SYSTEM | SYSTEM | PRIMARY | `system.dialog` effective | same |
| Editor | Editor | PRIMARY | always | save requires `files.manage`; Run requires `scripts.execute` |
| Network Map | Network Map | NETWORK | `tool.network-map` effective | Connect requires `network.connect` |
| Dark Web | Dark Web | NETWORK | always | buy requires `host.controls` |
| Botnet | Botnet | NETWORK | always (unchanged) | existing |
| Cloud servers | Cloud servers | NETWORK | always (unchanged) | existing |
| Work | Work | PROGRESSION | `activities.work` effective | apply/work require `activities.work` |
| Study | Study | PROGRESSION | `activities.learn` effective | start requires `activities.learn` |
| Training | Training | PROGRESSION | `activities.learn` effective | start requires `activities.learn` |
| Crime | Crime | PROGRESSION | `activities.crime` effective | start requires `activities.crime` |
| Factions | Factions | PROGRESSION | `factions.inspect` effective | join/work require `factions.manage` |
| Augmentations | Augmentations | PROGRESSION | `augmentations.inspect` effective | buy requires `augmentations.purchase`; install requires `prestige.install` |
| Settings | Settings | pinned | always | existing |

- Visibility follows the effective unlock set in `GameView.Unlocks.Unlocked`, so newly unlocked pages appear immediately without restart and disappear again when a run loses run-scoped unlocks (for example after prestige/new game). In Freeplay all authored unlocks are effective, so all pages are visible.
- Action-gate rules above only control presentation enablement and explanatory hints; Core remains the final validator and its rejection messages are shown on the page.
- `SYSTEM` shows a pending badge with the number of queued pending dialogue scenes from `GameView.Narrative.QueuedDialogueScenes` while the page is visible and the count is greater than zero.
- The existing two-line journal unseen indicator behavior is unchanged.

### 3.2 Page lifecycle and blocking

- The shell owns all page view models for its lifetime and disposes them on shell disposal. Centre views stay hosted and are shown/hidden by visibility so selection, drafts and scroll positions survive page switches.
- Selecting a page deactivates the previous page, selects the new one and activates it. Query-backed pages issue queries only while active; activation always requests a fresh load. Leaving a page stops starting new loads and discards results that arrive after deactivation.
- Focused-activity blocking spans every destination: while `ActivityPresenter.IsBlocking` is true, all non-Workspace navigation is disabled and cannot change the selected page; if blocking starts while another page is selected, the shell deactivates that page and returns to Workspace with the Terminal tab active. When blocking ends, navigation re-enables while the shell remains on Workspace/Terminal. A shell created or restored while already blocking starts on Workspace/Terminal with non-Workspace destinations disabled.
- Runtime replacement (save/load, new game) and in-place prestige keep the shell alive. On replacement every page drops in-flight query results, clears run-specific presentation state (selections, drafts, editor tabs, dialogue paths, Network Map state), and reloads from the new runtime. If the selected page is no longer visible after the new runtime's unlocks arrive, the shell falls back to Workspace and deactivates the page.

## 4. Shared page infrastructure

All new infrastructure lives in `NullByte.Presentation`; no WPF types enter view models. New code uses the existing `ViewProjection`, `IDispatcher`, `IGame`, Rx view/event streams and typed `ICommand<TResult>`/`IQuery<TResult>` contracts.

### 4.1 Navigation model

- Extend `EnhancedPage` with every destination in §3.1.
- `EnhancedShellViewModel` exposes an ordered read-only `NavigationItems` collection of `EnhancedNavigationItem` descriptors plus one parameterized navigate command. Each item carries its page ID, label, group, visibility, selected state, enabled state and optional badge count, derived from shell state and a projected unlock view; the view owns icons and templates through a page-ID-to-icon mapping and renders all tabs through one shared `NavigationTabButton` template.
- Navigation items are rebuilt/updated only when visibility, selection, enabled state or badge changes (sequence/equality checked); the existing hard-coded per-page `ShowBotnetCommand`/`ShowCloudServersCommand`/`ShowSettingsCommand` booleans are replaced rather than kept as compatibility aliases.
- Navigation state is runtime-only; nothing is written to `PresentationSettings` or saves.

### 4.2 Page base and shared helpers

- **`EnhancedPageViewModel` (abstract):** base for new pages, implementing an `IEnhancedPage` activation contract (`ActivateAsync`, `Deactivate`, `Dispose`). It owns the page's `IGame` (the session), `IDispatcher`, projections and status/busy state, and provides:
  - activation-aware view projection bindings built on `ViewProjection` with change filtering so equal projected values do not re-notify; page-specific selectors subscribe only to the view slices they need (`Player`, `Unlocks`, `Narrative`, `Activity`, etc.);
  - a **load coordinator** that runs at most one query load per page, coalesces requests made while a load is in flight into one follow-up load, applies only the newest load's result through `TryPost`, and drops results after disposal, deactivation, runtime replacement or superseding load;
  - a **runtime-replacement guard** that observes the active runtime behind the session (checking `IGameSession.Active` on view delivery) and invalidates in-flight work and raises a virtual reset hook that clears page presentation state before reloading;
  - a **command helper** `SubmitAsync` that clears/marks status, sets `IsBusy`, sends as `Actor.Ui`, maps rejection/failure/exception to the page status with Core's message (falling back to a page-supplied message), invokes on-success status/reload callbacks only when the runtime and page are still current, and always clears busy state;
  - **event triggers** through a small reusable observer over `IGame.Events` (dispatcher-marshalled, generation-guarded, disposed with the page) for events that should refresh a page catalog (see per-page triggers below);
  - `Status` and `StatusIsError` so shared views show informational and error status with theme brushes instead of always red.
- **`EnhancedCatalogPageViewModel<TItem>` (abstract, derives from `EnhancedPageViewModel`):** shared catalog/list-detail behavior used where it fits (Dark Web, Work, Study/Training course base, Crime, Factions, Augmentations):
  - loads its catalog query on activation, preserves selection and item identity by stable content ID across refresh, falls back to the first item when the selected item disappears, and reconciles rows in place rather than clearing/rebuilding every refresh;
  - exposes shared selection and busy state, maps `SendCommand` results to status, triggers reload after successful actions and exposes an empty-state message;
  - supports multiple queries per page load (Augmentations loads its catalog plus faction names) with all results applied atomically under the same newest-load guard;
  - subclasses own query-to-row mapping, action commands, enable predicates and refresh triggers. Pages with specialized interaction (SYSTEM conversation, Network Map topology/inspector, Editor documents) derive from `EnhancedPageViewModel` only and reuse its load/command/projection/event helpers rather than the catalog base.
- **`EnhancedFormatting` (internal shared helper):** moves/reuses the skill-rate and elapsed formatting already in `ActivityDisplay` and adds common money, percentage, duration, XP and requirement formatting so pages and the activity presenter share one formatting implementation. No page reimplements skill/XP/money formatting.
- **`IScriptControl` (narrow Presentation abstraction):** `Start(string hostname, string path, string source)` and `Task CancelAllAsync()`, implemented by the existing `ScriptRunner`, injected from `App` through `MainWindowViewModel.AttachGame` into the Enhanced shell (optional for tests). Used by Editor Run (start) and Augmentations install (cancel all scripts before prestige, matching terminal `install`). No Core/Scripting contract changes.

### 4.3 Shared presentation resources

- Add reusable styles to `Resources/EnhancedTheme.xaml` and `Resources/EnhancedStyles.xaml`: page heading/subtitle, section label, form field/row, selectable list/card row with selected state, chip/badge (owned/pending/status), empty-state text, shared info/error status line, and confirm/cancel action row. All colours come from theme brushes via `DynamicResource`; no page hard-codes colours.
- Add shared view chrome/templates where pages are structurally identical: a common page container (`ScrollViewer` + max width + heading + status area) and one shared course page view used by both Study and Training.
- Existing page views may keep their current markup; new pages adopt the shared styles rather than inventing parallel styles.
- Page views remain views only: focus, AvalonEdit/Nodify element setup and visibility triggers belong in XAML/code-behind; view models expose bindable state and commands.

## 5. Page behavior

All pages keep the shell's right `Overview` panel visible, preserve drafts/selections across page switches, clear run-specific state on runtime replacement, and submit mutations as `Actor.Ui`. Starting any activity uses `ActivityMode.Focused` (matching the terminal and old pages), which triggers the existing blocking path and returns to Workspace/Terminal with the focused activity panel.

### 5.1 Dark Web

- Lists program offers from `GetProgramCatalogQuery`, sorted by price ascending then name; each row/card shows name, description, price, owned state and purchase action.
- Action enabled when the offer is not owned, `host.controls` is effective and the current view money covers the price (`InsufficientFunds` re-evaluated from `GameView.Player.Money` without re-querying on every tick); purchase submits `PurchaseProgramCommand` and reports Core's message, success text includes program name and price, then reloads.
- Refreshes on activation, after purchase, on `ProgramPurchased` and `UnlockGranted` events and runtime replacement.
- Empty catalog shows a shared empty state.

### 5.2 Work

- Loads companies from `GetActivityCatalogQuery.Companies`. Left list shows companies with employment summary; detail shows description, reputation and each career/rank with salary/s, reputation/s, XP/s, skill/reputation requirements text and current rank marker. Employed company shows current career/rank and promotion progress toward the next rank when one exists; unqualified actions rely on Core rejection, but actions follow the Core employment model: apply to a career when not employed at that company, work in the current career when employed.
- Actions submit `ApplyForCompanyCommand(companyId, careerId)` and `StartCompanyWorkCommand(companyId, careerId)`; both require `activities.work`; success/error messages appear in the page status and reload the catalog.
- Refreshes on activation, after actions, on `CompanyHired`/`CompanyPromoted`, `ActivityStarted`/`ActivityStopped` and skill/unlock changes; promotion progress recalculates from refreshed query reputation.

### 5.3 Study and Training

- One shared course page implementation parameterized by `FacilityKind` (`University` for Study, `Gym` for Training) and the matching start command (`StartStudyCommand`/`StartTrainingCommand`), with two rail destinations and page titles.
- Loads `GetActivityCatalogQuery`; shows facility choices (first facility selected by default, selection preserved by ID) with their experience/cost multipliers, and courses valid for that facility showing cost/s and XP/s for the selected facility; courses not allowed at the selected facility are visibly unavailable/disabled.
- Training additionally shows each course's primary skill level, progress bar and “next level in” ETA from `GameView.Player.Skills` (`remaining XP / selected-offer XP/s` when rate > 0); Study shows rates and cost only.
- Start submits the facility/course focused command with the selected facility and course; actions are disabled while busy or when the facility does not allow the course.
- Refreshes on activation, after start, on skill changes (Training progress), unlock changes and runtime replacement.

### 5.4 Crime

- Loads crimes from `GetActivityCatalogQuery.Crimes`; table rows show name, duration, reward on success, success chance, expected money/s (`successChance × moneyReward / durationSeconds`), XP per success and risk label (`Low` ≥ 50%, `Medium` ≥ 15%, otherwise `High`), ordered by expected money/s descending with stable name tie-break.
- Starting the selected crime submits `StartCrimeCommand(crimeId)` focused; action disabled while busy. Crime repeats in Core until stopped; stop/focus/background remain with the existing activity panel.
- Refreshes on activation, after start, on `ActivityStopped`/`CrimeCompleted`, skill/unlock changes and runtime replacement.

### 5.5 Factions

- Loads `GetFactionsQuery`; list shows factions with membership status (`Member`, `Invitation received`, `Closed: enemy membership`, `No invitation`), detail shows description, requirements text, enemies (resolved to names where available), reputation, favor and offered work kinds.
- Join action enabled only when invited and not joined and `factions.manage` is effective; submits `JoinFactionCommand`. Work buttons appear per offered kind (`Hacking`, `Field`, `Security`) and are enabled only when joined, offered and `factions.manage` is effective; submit `StartFactionWorkCommand(factionId, kind)`.
- Refreshes on activation, after actions, on `FactionInvited`, `FactionJoined`, `ActivityStopped`, `PrestigeCompleted`, unlock changes and runtime replacement.

### 5.6 Augmentations

- Loads `GetAugmentationCatalogQuery` and `GetFactionsQuery` (seller names) in one page load. Shows installed augmentations with levels, queued augmentations, install count, offers and an install section.
- Offer rows/cards show name, description, seller name, price, required reputation, repeatability, prerequisites, effects (`modifier × multiplier`), installed level, queued count and availability text mapped from `AugmentationAvailability`; buy action is enabled only when availability is `Available` and `augmentations.purchase` is effective, submits `PurchaseAugmentationCommand(id)` and reports Core success/rejection before reloading.
- Install section shows the resulting installed levels and favor conversion preview from the catalog query (`FavorBeforeInstallation` → `FavorAfterInstallation`). Install requires queued augmentations and `prestige.install`; choosing Install shows an on-page confirm/cancel step stating the new run resets progress; confirm awaits `IScriptControl.CancelAllAsync()` then submits `InstallAugmentationsCommand` as `Actor.Ui`, shows success/failure status and reloads. Cancel leaves everything unchanged.
- Refreshes on activation, after purchase/install, on `AugmentationPurchased`, `AugmentationInstalled`, `PrestigeCompleted`, `FactionInvited`/`FactionJoined`, `ActivityStopped`, unlock changes and runtime replacement. If prestige resets the page's unlock gate, the shell falls back to Workspace as in §3.2.

### 5.7 SYSTEM

- Visible with `system.dialog`; pending badge follows queued scenes. Loads `GetDialogueEntriesQuery` on activation, showing pending scenes, topics and completed replay entries with kind/category/act/title and `PENDING`/`COMPLETED` status markers; first activation selects the first pending entry when one exists.
- Selecting an entry resets the tentative reply path to empty, queries `GetDialogueConversationQuery(entryId, [])` and displays node text, conditional additions and reply options; selecting a reply appends its ID and re-queries the conversation. Completed scenes replay their committed path read-only (no completion resubmission); topics can start a new conversation each time.
- When the conversation result is `IsComplete` and the entry is not an already-completed scene, the page automatically submits `CompleteDialogueEntryCommand(entryId, replyPath)` once per completed path, records completion through Core, reloads entries and reports the Core result; rejected completion keeps the current conversation and shows the message. Conversation request IDs/generation guards drop stale results when switching entries, replying quickly or replacing the runtime.
- The tentative path is view-model state only; it is discarded on entry switch, runtime replacement and disposal, and is independent of the terminal `system` command's session path.
- Refreshes entries on `DialogueSceneQueued`, `DialogueEntryCompleted`, unlock changes and runtime replacement; empty state is “No topics or pending transmissions are available.”

### 5.8 Network Map

- Visible when `tool.network-map` is effective; loads `GetNetworkOverviewQuery` on activation and refreshes on `ServersDiscovered`, `ServerConnected`, `RootAccessGranted`, `BackdoorCompleted`, `ServerPortOpened`, `AnalyzeCompleted`, current-server/view changes and runtime replacement.
- Header shows discovered/rooted/backdoored counts and current server. Two modes share search, filters, selection, inspector and refresh: a Nodify graph of discovered servers/edges (camera pan/zoom, current marker, root/backdoor indicators, port summary) and a Recon List table; view mode persists while the shell lives.
- Search matches hostnames case-insensitively; filters `Reachable from current`, `Root`, `Backdoor`, `Ports-ready` combine with AND; list sort modes are Distance from current (default, hostname tie-break), Name, Root first, Backdoor first, Ports-ready first, Most neighbours. Hops/path are computed in Presentation from the overview's connected discovered servers (BFS from current server); unreachable servers sort after reachable ones and show no route. Zero discovered and zero match states use shared empty-state messages.
- Selection is shared by graph/list/inspector and preserved by hostname across refreshes; inspector defaults to the current server when nothing is selected and loads `GetServerDetailsQuery(selectedHostname)` asynchronously with stale-result protection, showing money/max money, security/min, required hacking level, difficulty, growth, RAM, ports (supported/open/required), root/backdoor and discovered neighbours.
- Connect action is enabled when the selected server is not current, has a backdoor or is adjacent to current per the overview, and `network.connect` is effective; it submits `ConnectCommand(selectedHostname)` as `Actor.Ui`, reports success/rejection in the page status and refreshes topology/selection markers. Disabled reasons are shown in words (`Already connected`, missing capability, not adjacent/no backdoor).
- Graph node/edge models and layout are Presentation-only derived from immutable query DTOs; no Core rule is duplicated.

### 5.9 Editor

> **Superseded:** The full legacy-parity, full-shell Editor is specified in `ENHANCED_BUILT_IN_EDITOR.md`. The reduced section below is retained as draft context only and is not an implementation requirement.

- Rail page visible always; works against the current server (`GameView.Player.CurrentServer`). Uses AvalonEdit (`AvalonEdit` 6.3.1.120 package added to `NullByte.Presentation`) for line numbers, undo/redo and C# syntax highlighting (`.cs`), plain text for other files. No Roslyn completion/language service.
- Explorer shows the current server's directory tree lazily via `GetDirectoryListingQuery`; expanding a directory loads its children; it refreshes on activation, `FileCreated`/`FileModified`/`FileDeleted`/`WorkingDirectoryChanged`, current server changes and runtime replacement, preserving expanded nodes that still exist where practical.
- Opening a file creates or activates a tab using `GetFileContentQuery` (not `ReadFileCommand`, so browsing in the Editor does not emit `FileRead` or record discoveries; reading for discovery remains the terminal/read command path). Documents are keyed by hostname + path; multiple tabs are supported; text editing is in-memory until Save; dirty state is content differing from the loaded/saved baseline; UTF-8 byte size and language/file info update from the buffer.
- Saving writes through `WriteFileCommand` using a server-root path while the document's server is current; Save is disabled with a hint when `files.manage` is not effective or the document's server is not current. Modified files refresh clean open documents on external change; dirty documents keep their buffer and show a stale/modified notice. Closing a dirty tab requires inline confirm/cancel; clean tabs close immediately.
- New script creates an untitled `.cs` document and Save As takes a server-root file path; saving creates/overwrites through Core. `Run Script` is available for `.cs` documents on the current server when `scripts.execute` is effective; it saves dirty content first (aborting run if save fails) and starts the script through `IScriptControl.Start(currentServer, path, content)`. Script output and compile errors continue to appear in the Workspace terminal notifications; no in-editor Problems/Output panel is added.
- On current-server change, documents from the old server remain visible read-only (Save disabled) until that server is current again; on runtime replacement all documents are closed/discarded with a status notice. No host filesystem access and no persistence across restarts/saves.

## 6. Dependencies and migration

- `NullByte.Presentation.csproj` adds `AvalonEdit` `6.3.1.120` and `Nodify` `7.3.0` only (same versions used by `v0.8.5`).
- `ScriptRunner` implements the new narrow `IScriptControl`; `App` passes it through `MainWindowViewModel.AttachGame` into `EnhancedShellViewModel`. Tests provide a fake or omit it where not needed.
- No Core, `ScriptApi` or `Scripting` changes, no content/save/settings changes, no data migration.
- Existing Enhanced pages' view-model behavior and tests remain valid except for the navigation API refactor and any behavior-neutral move onto shared activation/status helpers. Classic shell is untouched.

## 7. Implementation phases

1. **Shared infrastructure and navigation:** add `EnhancedPageViewModel`, load coordinator, event observer, `EnhancedCatalogPageViewModel`, `EnhancedFormatting`, shared styles/chrome, navigation descriptors/rail layout and gating/blocking/fallback logic. Adapt existing Enhanced pages' navigation/activation integration and tests. Outcome: existing shell works through descriptors; new infrastructure unit-tested.
2. **Catalog pages — economy and activities:** implement Dark Web, Work, Study/Training (shared course page), Crime on the shared catalog base. Outcome: these pages visible under their unlocks and fully interactive.
3. **Progression and dialogue pages:** implement Factions, Augmentations (including install confirm and `IScriptControl` cancellation) and SYSTEM conversation page. Outcome: progression and dialogue flows available outside the terminal.
4. **Network Map:** add Nodify package and implement graph/list/inspector/filter/sort/search/Connect page. Outcome: map page parity within §5.8 scope.
5. **Editor:** add AvalonEdit package and `IScriptControl` wiring; implement Explorer, tabs, dirty/save/save-as, read-only cross-server state and script run. Outcome: editor page parity within §5.9 scope.
6. **Verification and documentation:** complete page/base/navigation tests, update `Docs/WPF.md`, run full verification commands.

## 8. Acceptance criteria

- **AC-01 (navigation):** All ten new destinations appear in the rail under their groups and are selectable once visible; `Settings` stays pinned; rail navigation scrolls rather than clipping at 1200×800; selected/unselected/disabled styling matches existing rail tokens.
- **AC-02 (gating):** Each gated destination becomes visible as soon as its unlock/program becomes effective, and disappears when a new runtime no longer has it; a selected page that disappears falls back to Workspace; action buttons respect the action gates in §3.1 and Core rejections still display Core messages.
- **AC-03 (blocking):** Starting a focused activity from any new page returns to Workspace/Terminal, deactivates the previous page and disables all non-Workspace navigation; restored blocking starts on Workspace/Terminal; ending blocking re-enables navigation without changing page.
- **AC-04 (shared page base):** Activation loads queries only while visible; at most one load runs and a request during a load produces exactly one follow-up; superseded/deactivated/disposed results never update state; command failure/success follows `SubmitAsync` status rules and busy state clears; runtime replacement drops in-flight results, resets page state and reloads.
- **AC-05 (catalog base):** Refreshes preserve item identity and selection by content ID, fall back to first item when selection disappears, expose empty states and reload after successful actions; no mutable game state is accessed.
- **AC-06 (Dark Web):** Offers are price-then-name ordered, owned/funds/unlock states show correctly, purchase submits `PurchaseProgramCommand` as `Actor.Ui`, success/rejection messages and reload are correct, and purchasing `network-map` makes Network Map appear.
- **AC-07 (Work):** Companies/careers/ranks render from the catalog with current employment markers and promotion info; Apply and Work submit the correct commands for the selected company/career and handle rejection without optimistic mutation.
- **AC-08 (Study/Training):** Facility selection defaults to the first and persists by ID; course availability/cost/XP rates reflect the selected facility; Training shows skill progress/ETA from `GameView.Player.Skills`; Start submits the matching focused course command for the selected facility.
- **AC-09 (Crime):** Rows show duration, reward, chance, expected money/s and risk in the specified sort order; Start submits `StartCrimeCommand` focused for the selected crime.
- **AC-10 (Factions):** List/detail show membership status, requirements, enemies, reputation, favor and work kinds; Join and each work action enforce invitation/membership/work-kind and `factions.manage` enablement and submit the correct commands.
- **AC-11 (Augmentations):** Installed, queued, offer details, seller names and availability render; Buy submits `PurchaseAugmentationCommand`; Install preview shows levels and favor conversion, requires confirm/cancel, cancels scripts before submitting `InstallAugmentationsCommand`, and handles success/reset/rejection.
- **AC-12 (SYSTEM):** Pending badge counts queued scenes; entries/statuses render; replies advance the tentative path and automatic completion submits once for terminal turns; completed scenes replay read-only; stale conversation results are discarded; entry switch/runtime replacement discard tentative paths; no change mutates state before successful completion.
- **AC-13 (Network Map):** Overview counts/graph/list reflect discovered servers/current/root/backdoor/ports; search/filters/sort/hops behave per §5.8; selection persists across refresh; inspector loads selected details with stale protection; Connect enablement/reasons match §5.8 and submits `ConnectCommand`; empty states show for zero discovered/matches.
- **AC-14 (Editor — superseded):** Replaced by the acceptance criteria in `ENHANCED_BUILT_IN_EDITOR.md`; the reduced §5.9 criterion does not apply.
- **AC-15 (disposal and session safety):** Disposing the shell disposes every new page, stopping projections/event subscriptions/loads; late query/command continuations after disposal or replacement change no exposed state.
- **AC-16 (no regression):** Existing Enhanced Workspace/Journal/Botnet/Cloud servers/Settings/Overview behaviors, Classic shell behavior, terminal commands, Core tests and save/load/new-game/prestige flows remain unchanged against the existing suite.

## 9. Verification and documentation

- Add tests under `NullByte.Presentation.Tests/Pages/` for the page base (activation, coalescing, stale/dispose/replacement, command status), event observer, navigation descriptors/gating/blocking/fallback and catalog reconciliation; add per-page view-model tests covering mapping, enable predicates, commands as `Actor.Ui`, rejection/status handling, stale async results, runtime replacement and disposal.
- Use the existing `Infrastructure/` fakes (`FakeGame`, `QueuedDispatcher`, `ImmediateDispatcher`) and add shared session/replacement fakes there only where reused across page tests. Keep deterministic, no wall-clock sleeps.
- Update `EnhancedShellViewModelTests`, `EnhancedShellViewTests`, `BotnetViewModel`/`CloudServers` tests for the navigation API and activation changes; add XAML/template presence tests for shared views where existing view tests cover shell markup.
- Run `dotnet test NullByte.Presentation.Tests`, then `dotnet test NullByte.slnx`, `dotnet build NullByte.slnx`, and `dotnet format NullByte.slnx --verify-no-changes --severity warn`; report only commands actually run.
- Update `Docs/WPF.md` (Enhanced shell layout/navigation, shared page infrastructure, each new page's behavior and ownership). Do not edit generated wiki output or add history to living docs.
- Do not launch the WPF application; visual inspection of the new pages and rail layout remains the user's responsibility.

## 10. Open questions and risks

- **Editor scope (resolved):** `ENHANCED_BUILT_IN_EDITOR.md` replaces the reduced §5.9 proposal with full legacy parity and the full-shell Enhanced destination; no open Editor scope question remains in this draft.
- **Rail grouping visuals (open):** The group names/order in §3.1 are proposed; icons, captions and scroll behaviour need approval/visual verification against the Enhanced style.
- **Risk — event-triggered catalog freshness:** Catalog pages do not tick reputation live. If players expect live reputation/favor freshness while a page is open during background work, either add a later view section or an explicit refresh policy; this spec keeps queries event/action/activation-driven.
- **Risk — Editor side effects (resolved):** The replacement editor specification keeps Explorer/language-service reads free of `FileRead`/discovery events and keeps discoveries on the terminal/read-command path; it defines its own guarded save contract.
- **Risk — `IScriptControl` wiring:** Adding the interface touches `App`/`MainWindowViewModel.AttachGame` signatures and existing tests; keep it optional and behavior-neutral for existing pages.
