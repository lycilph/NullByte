# Enhanced Network Map

**Status:** Approved — ready for implementation; task tracking in §8
**Owning areas:** `NullByte.Core` (network overview query fields), `NullByte.Presentation` (full-window shell destination, Network Map view model and view)
**Supersedes:** The Network Map parts of `Specs/ENHANCED_REMAINING_PAGES.md` (§3.1, §3.2, §5.8 and AC-13 as applied to Network Map), including its minimap, keyboard-traversal, `NEW`-marker and camera non-goals and its no-Core-changes restriction for this page. That draft remains authoritative for the other remaining pages.
**Legacy reference:** The implemented `v0.8.5` `Specs/NETWORK_MAP_SPECIFICATION.md` and its combined Tactical Graph / Recon List page.

## 1. Context and problem

The `v0.8.5` game has a full-window Network Map page after purchasing Network Map Software. It combines a pan/zoom **Tactical Graph** and a searchable, filterable **Recon List** over the same discovered-server topology, with one shared inspector, minimap, keyboard traversal, new-host markers, automatic camera fitting and a Connect action. The rewrite currently has no Network Map page. `tool.network-map` is already a capability unlock granted by purchasing the `network-map` program, but it gates no surface.

The rewrite's `GetNetworkOverviewQuery` does not yet carry the two port counts or the authoritative Connect eligibility that the legacy page relied on, and its `NetworkServerSummaryQueryResult` uses stable `ServerId` values and connected-discovered hostnames instead of legacy IDs. The page must therefore restore legacy behavior on top of the new contracts, not copy the old view model unchanged.

## 2. Goals and non-goals

### Goals

- Restore the full `v0.8.5` Network Map as an exclusive, full-shell Enhanced destination with the same editor-style Back header, launched from the Enhanced rail when `tool.network-map` is effective.
- Preserve legacy visual structure and behavior: header counts, shared search and view toggle, Tactical Graph, Recon List, shared inspector, graph and list minimaps, keyboard traversal, `NEW` markers, camera pan/zoom/FIT/auto-fit behavior, search-to-locate, filters, all sort modes, hop/path derivation and Connect.
- Add a compact server-details block to the existing inspector using `GetServerDetailsQuery`.
- Extend `GetNetworkOverviewQuery` with opened/required port counts and Core's Connect eligibility so the overview remains the page's single topology source and Connect rules are not duplicated.
- Keep the page WPF-free at the view-model boundary, use the shared Enhanced query-page lifecycle and the existing theme, and preserve existing pages, the Classic shell, saves and content.

### Non-goals

- Any new gameplay command, query, event, save field, setting or content change. The only Core contract change is the additive overview result fields in §4.
- Persisting view mode, search, filters, sort, selection, camera, ranks or `NEW` state across application restarts, saves, new games or shell recreation.
- Changing Core's Connect validation rules, multi-hop auto-travel, or allowing Connect to any non-adjacent server without a backdoor.
- Adding the page to the Classic shell, adding a terminal `map` command, adding Dark Web, changing the rail into grouped sections, or changing other Enhanced pages.
- Reproducing unrelated legacy editor/file/terminal surfaces; the map remains read-only except for selection, view controls, inspection and Connect.
- Displaying undiscovered servers, edge hover/click targets, edge labels, server dragging/pinning, force-directed layout or custom persisted layouts.

## 3. Placement, entry and lifecycle

### 3.1 Full-window destination

- The Network Map is a full-shell destination like the built-in Editor: while active it replaces the left rail, centre page and right Overview panel beneath the window title bar. Window-owned startup overlay, debug drawer and global shell shortcuts remain owned by the window.
- The page owns a header bar matching the editor's header structure and styling: an in-page **Back** control with the house icon, a chevron separator, the accent-coloured `Network Map` breadcrumb, and the legacy discovered / rooted / backdoored counts aligned right. It does not show the editor's RAM pill, help or Settings controls.
- The page body, shared toolbar, contextual graph/list toolbar, main surface plus 320 px inspector and footer follow the legacy layout in §5.

### 3.2 Entry and exit

- The Enhanced rail adds an always-laid-out **Network Map** action adjacent to the existing network destinations, visible only when `tool.network-map` is in the effective unlock set. It opens the full-window page.
- Opening records the currently selected ordinary Enhanced page as the return target. **Back** deactivates the Network Map, hides it, selects that recorded page again and activates that page if needed.
- If the recorded return page is no longer available (its unlock disappeared, it was closed by focused-activity blocking, or the shell has no usable target), Back falls back to Workspace/Terminal.
- Opening the Network Map is blocked while a focused activity is blocking. If blocking starts while the Network Map is open, the shell deactivates and closes it and returns to Workspace/Terminal, matching the editor. When blocking ends the shell does not reopen the map.
- Opening the page while the Editor or System page is active is not a separate entry path; those destinations own the full window and their rail is hidden until Back returns to the ordinary shell.
- Switching to the Classic interface closes the Network Map (deactivating it); returning to Enhanced starts on an ordinary page and the map is reopened explicitly from the rail.

### 3.3 State and guards

- The shell owns one Network Map view model for its lifetime and disposes it with the shell. While the shell lives, Back and re-entry retain selection, search text, filters, sort mode and view mode. Re-entry reloads topology, re-enables auto-fit for the new activation and preserves a still-existing selection by `ServerId` (otherwise falls back to the current server).
- Queries run only while the page is active. Activation always requests a fresh load; deactivation stops starting loads and discards in-flight query and inspector-details results. The page uses the shared `EnhancedQueryPageViewModel` one-load-at-a-time/one-coalesced-follow-up and generation/runtime guards.
- Focused-activity blocking, runtime replacement, new-game start and disposal follow the same shell rules as the editor. On a runtime replacement while the page remains open, the page drops in-flight work, clears selection, search, filters, sort, view mode, stable graph ranks, `NEW` state and inspector details, then reloads from the new runtime with the default state (Graph view, Distance sort, no search/filters, current server selected, auto-fit). If `tool.network-map` is not effective in the replacement runtime, the shell closes the page and returns to Workspace/Terminal.
- On new-game start the shell closes the Network Map and shows Workspace/Terminal. Disposing the shell stops all page projections, subscriptions and pending continuations.

## 4. Data and contracts

### 4.1 Core overview query extension

Extend `NetworkServerSummaryQueryResult` with three appended fields:

- `OpenedPortCount` — number of open ports on the server.
- `RequiredPortCount` — number of ports required to root the server.
- `CanConnect` — whether the target server would pass `ConnectCommandHandler` acceptance for the current player: it is discovered (all overview entries are), is not the current server, and is either directly connected to the current server or has a backdoor.

The fields are populated by `NetworkHandlers.Handle(GetNetworkOverviewQuery)` from read-only server state. `CanConnect` mirrors the handler's target/adjacency/backdoor rules and does not itself grant any mutation or bypass the `network.connect` capability gate. Existing positional construction and consumers remain source-compatible via appended default values or are updated in the same change.

`GetNetworkOverviewQuery` remains the only topology query: discovered servers in hostname order, discovered-to-discovered adjacency, current/root/backdoor flags, port counts and Connect eligibility. No new query, command or event is added.

### 4.2 Existing data used

- `GetServerDetailsQuery(selectedHostname)` loads the inspector's new details block. It returns `null` when the selected server is no longer present or discovered.
- `GameView.Player.CurrentServer` and `.HomeServer` supply current and authored-home labels; the home marker is applied only when the authored home server is discovered, otherwise layout falls back to the first discovered server without marking it home.
- `GameView.Unlocks.Unlocked` supplies `tool.network-map` visibility and the `network.connect` action gate.
- `NetworkServerSummaryQueryResult.ServerId` is the selection and refresh identity; hostname is the display label. The page preserves selection by `ServerId` across refreshes and falls back by hostname only when no matching ID remains.

### 4.3 Presentation derivation

Presentation computes adjacency (defensively symmetrised from connected discovered hostnames), BFS hops and successor/predecessor paths from the current server, neighbour lists, home-anchored BFS layout with BFS-depth layers, barycentre ordering, stable ranks, unreachable-server tray, home-anchored minimap coordinates and display models. These are Presentation-only derivations from immutable query results; no gameplay rule is moved out of Core.

## 5. User-visible behavior

### 5.1 Page chrome and shared toolbar

- Header: Back, breadcrumb, and `N discovered · N rooted · N backdoored` counts.
- Shared toolbar: hostname search labelled `Search hosts (Ctrl+F)` with a `No hosts match` hint in graph view; `Tactical Graph [G]` and `Recon List [L]` view toggle.
- Graph contextual toolbar: `FIT`, `YOU` (centre current server), zoom out, zoom percentage, zoom in, conditional `● N new hosts` affordance, and the legacy interaction hint text.
- List contextual toolbar: AND-combined `Reachable`, `Root`, `Backdoor`, `Ports-ready` toggle chips, sort selector (`Distance from you` default, `Name`, `Root first`, `Backdoor first`, `Ports-ready first`, `Most neighbours`), `Showing X of Y`, and `Clear all`.
- Footer: selected/inspected server summary with hop and view wording on the left, page status (load/command result or Core rejection) on the right.
- All colours come from existing Enhanced theme brushes through `DynamicResource`; Nodify colour keys are mapped into the Enhanced resource dictionaries rather than hard-coded.

### 5.2 Shared state and selection

- One selection is shared by graph nodes, list rows, path hops, neighbour chips, minimap dots and the inspector. Selecting a node clears its `NEW` marker. Clicking a path hop or neighbour selects it.
- With no selection, the inspector shows the current server; a zero-match list shows the inspector placeholder instead. On first load the current server is selected. Selection is re-resolved by `ServerId` after every refresh and refresh/reload does not reset search, filters, sort, view mode or selection.
- Search is trimmed case-insensitive substring matching on hostname. It filters the Recon List and dims non-matching graph nodes/edges; Enter in the search box selects the first matching server, and in graph view also centres the camera on it.
- Reveal-on-select: selecting a server that is currently hidden by search or filters (for example via a path hop or neighbour chip) clears search and filters while preserving sort, so both views and the inspector stay consistent.
- View mode defaults to Tactical Graph. `G` and `L` switch views except while typing in a text box or interacting with a select; switching preserves selection, search, filters, sort and inspector content. View mode is retained while the shell lives and reset by runtime replacement.

### 5.3 Tactical Graph

- The graph is a read-only Nodify editor (`Nodify` 7.3.0, Presentation only): pan, mouse-wheel zoom at cursor (Ctrl+wheel also remains valid), FIT and centre-you use editor gestures; selection, node dragging, connector editing, cutting and selection-drag gestures are disabled. Nodes are focusable buttons hosted by item containers.
- **Layout:** BFS layer from the authored home server is the horizontal layer; hosts unreachable from home are placed in a labelled dashed tray below the layers with tray-internal links drawn; unreachable hosts are never given a fake layer. Ordering within layers uses 2-3 barycentre sweeps seeded by stable per-server ranks so an unchanged topology does not reshuffle. New nodes insert by barycentre and carry `NEW` until selected or cleared by the next refresh.
- **Nodes:** 190x78 compact cards showing hostname, `NEW`, `HOME` marker for the authored home server, `ROOT` / `BD` chips versus muted no-root/no-backdoor wording, one pip per required port plus numeric `n/m` and `R` only when at least one port is required and all are open, and a `YOU`/`HERE` marker on the current server. Every state is distinguishable without colour via text, chips, pips and glyphs.
- **Edges:** cubic bezier connections between node edge anchors, undirected, no arrowheads. Edges incident to the current server are emphasised; the shortest path current-to-selected is accent-coloured, dashed and animated; unrelated nodes and edges dim to 35% while a selection is active or search is filtering.
- **Camera:** zoom range 25%-250%; auto-fit applies on first load and after discoveries only while the camera is untouched. Any manual pan/zoom exits auto-fit for that activation, and further discoveries show the `● N new hosts` toolbar affordance instead of moving the view. `FIT` resets auto-fit and clears the count; `YOU`/`F` centres the current node without changing mode; travelling does not move the camera. Camera state is not persisted across shell recreation.
- **Keyboard in graph:** arrows move selection to the nearest adjacent neighbour in that direction (then nearest position, then hostname); Enter connects when eligible after selecting any focused node; Escape clears selection; `F` centres current server; `+`/`-` zoom; focus remains on the selected node after keyboard moves.
- **Graph minimap:** bottom-right inset with viewport rectangle, node marks, current/selected/home distinctions; clicking/dragging the minimap recentres/zooms the graph. `Ctrl+F` focuses search; search no-match is reported without removing the full topology from the graph.

### 5.4 Recon List

- A vertically virtualised `ListBox` (not wrapped in an outer `ScrollViewer`) with a visible keyboard-focus border and automation names summarising hostname, current/home, root, backdoor, ports and hops.
- Columns: host (with `>` selection gutter), status (`HERE` pill for current, `NO ROUTE` tag for unreachable), `ROOT`/`—`, `BD`/`—`, port pips + `n/m` + `R` when ports-ready, and hops from current (`0` current, `—` unreachable, sorted last under Distance).
- Search and filters apply live to the list; filters are AND-combined; `Ports-ready` requires at least one required port and `OpenedPortCount >= RequiredPortCount` (0/0 is never ready).
- Sort orders:
  - `Distance from you` — hops ascending with unreachable last, hostname tie-break (default).
  - `Name` — hostname case-insensitive.
  - `Root first`, `Backdoor first`, `Ports-ready first` — matching flag first, hostname tie-break.
  - `Most neighbours` — discovered neighbour count descending, hostname tie-break.
- Keyboard: search takes focus on entering list view; typing filters live; Down moves into the list; native list navigation drives selection and inspector; Escape clears search and returns focus to the list; `/` focuses search from elsewhere on the list page; Enter connects when eligible.
- The list-mode inspector includes the legacy home-anchored mini-map (does not re-layer from the current server, so it stays stable while travelling) with current/selected/home marks, path highlighting and click-to-select dots.
- Zero matches replaces the list with `No hosts match the current search and filters.` plus `Clear all`; the graph and its minimap still show the full unfiltered topology in that state.

### 5.5 Inspector, details and Connect

- The existing inspector layout is kept in order: `INSPECTOR` label, hostname with home marker, root/backdoor chips and words, derived status line, ports block with pips and ready/not-ready wording, `From you` hops, clickable shortest-path breadcrumb (`you › … › selected`), clickable neighbour chips, Connect button and reason, and the list-view mini-map.
- A compact **Details** block is added inside the inspector without rearranging those legacy sections. It loads asynchronously through `GetServerDetailsQuery(selectedHostname)` whenever the inspected hostname changes or a topology refresh reselects it, and shows:
  - money / maximum money;
  - security / minimum security;
  - required hacking level;
  - base difficulty and growth parameter;
  - RAM (GB);
  - supported, open and required ports;
  - root and backdoor state;
  - discovered neighbours.
  Values use the existing page display conventions and invariant formatting; missing/null details show an unavailable message while the legacy overview-based inspector remains usable. Results from a previous selection, runtime, deactivation or superseded request are discarded; a loading state never blocks the legacy inspector or Connect.
- **Connect enablement:** enabled exactly when a selected server exists, is not the current server, `CanConnect` from the overview is true, and `network.connect` is effective. Presentation re-checks the capability on unlock changes and only explains Core's answer; Core remains the final validator.
- Disabled Connect always gives a wording reason, not a bare grey button: no selection (`Select a server to connect.`), already current (`You are already here.`), missing capability (`Requires network.connect.`), no discovered path from current, or not adjacent and no backdoor with the next hop named (`travel via <next hop> first`). Backdoor/adjacent enabled reasons match the legacy wording.
- Activating Connect submits `ConnectCommand(selectedHostname)` as `Actor.Ui` through the shared page command path, disables while busy, shows `Connected to <hostname>.` on success or Core's rejection/exception message on failure, and refreshes topology and selection markers. A failed Connect never optimistically changes selection, topology or current-server markers.

### 5.6 States and refresh

| State | Behaviour |
|---|---|
| Zero discovered servers | Graph and list show `No servers have been discovered — use \`scan\` from a connected server.`; no inspector mini-map or graph nodes. |
| Zero search/filter matches in list | List shows `No hosts match the current search and filters.` with `Clear all`; inspector placeholder; graph/minimap still show full topology. |
| No selection | Inspector shows current server; graph has no selection dimming/path; list has no `>` row. |
| New discovery | Graph inserts by stable layout and tags `NEW`; list shows it in sort order; status announces discovery; camera auto-fits only if untouched, otherwise increments the new-host affordance. |
| Location change | `YOU`/`HERE` markers, current selection fallback, hops, paths, Connect eligibility and reasons recompute; selection, search, filters, sort, view mode and camera are preserved. |
| Root/backdoor/port/analyze event | Overview and details reload; chips, pips, filters/sorts and Connect eligibility update. |
| Runtime replacement | In-flight work and details drop; page state clears and reloads as in §3.3; closes if the unlock is gone. |
| Released/deactivated/disposed | In-flight work and details drop; no exposed state changes after Back, blocking, interface switch, new game or disposal. |

Refresh triggers: activation; `ServersDiscovered`, `ServerConnected`, `RootAccessGranted`, `BackdoorCompleted`, `ServerPortOpened`, `AnalyzeCompleted`; current-server or discovered-count view changes; effective unlock changes for `tool.network-map`/`network.connect`; runtime replacement; and after successful Connect. No polling or per-tick querying is added.

## 6. Architecture and ownership

- **`NullByte.Core`:** extend `NetworkQueryResults.cs` and `NetworkHandlers.cs` only as described in §4.1. Keep Connect validation in `ConnectCommandHandler`; the overview's `CanConnect` is a read-only mirror of that handler's target rules. No change to `ConnectCommand`, capability gates, state mutation, views or snapshot/save format.
- **`NullByte.Presentation`:**
  - Add `Nodify` 7.3.0 to `NullByte.Presentation.csproj` and map Nodify resource keys into the Enhanced resource dictionaries (`EnhancedTheme.xaml`/companion resource) so no page-local palette is invented.
  - Add the page view model under `Interfaces/Enhanced/ViewModels/NetworkMap/`, deriving from `EnhancedQueryPageViewModel` (not the activity/catalog base) and reusing its load coordinator, generation/runtime/event guards, `Submit` status handling and disposal. Extend shared helpers only where needed for custom success messages; do not duplicate lifecycle logic.
  - Keep the view model WPF-free: no `System.Windows`, `Nodify`, controls or keyboard types. Use presentation-neutral direction/point/request models for keyboard traversal, layout, minimap and camera requests.
  - Port pure topology, layout, filter/sort, node/connection/tray/minimap models from `v0.8.5` adaptation; they own no mutable game state.
  - Add `Views/NetworkMap/NetworkMapPageView.xaml(.cs)` containing only view concerns: Nodify editor setup/read-only gestures, camera application, focus movement, list scroll-into-view, keyboard guards while typing and drag-vs-click behavior. Bind data, commands and states to the view model.
  - Integrate the page into `EnhancedShellViewModel`/`EnhancedShellView` as an exclusive full-window destination with a recorded return page, rail action visibility from `tool.network-map`, open/Back commands, focused-activity blocking, runtime replacement, new-game/interface-change closure, hosted view visibility and disposal. The page is not a centre page inside the normal three-column shell.
- **No other projects:** `ScriptApi`, `Scripting`, `Classic`, content and persistence are untouched. Terminal completion/scripting consumers of `GetNetworkOverviewQuery` continue to receive the same hostname/adjacency data plus additive fields.

## 7. Dependencies and migration

- Add `Nodify` 7.3.0 to `NullByte.Presentation.csproj` only.
- Extend `NetworkServerSummaryQueryResult` with appended fields; update Core handler and tests in the same change. Existing consumers that only read hostname/links/flags need no behavior change.
- No save, settings, content or snapshot migration. No compatibility shim for legacy saves or old page namespaces.
- Existing Enhanced pages, Editor, System, Classic shell and overlay behavior remain unchanged.

## 8. Implementation tasks and tracking

Implement in the order below unless a dependency note allows otherwise. Check off a task only when its acceptance criteria and verification are complete. Tasks 3 and 4 both edit the Network Map view model and must be done sequentially; tasks 5 and 6 both touch the page view and shell host and should be reviewed together where they overlap.

- [x] **Task 1 — Extend the Core network overview contract**
  - **Outcome:** `GetNetworkOverviewQuery` supplies the port counts and authoritative Connect eligibility needed by the map without adding queries or duplicating Connect rules in Presentation.
  - **Scope:** Extend `NetworkServerSummaryQueryResult` with `OpenedPortCount`, `RequiredPortCount` and `CanConnect`; populate them in `NetworkHandlers.Handle(GetNetworkOverviewQuery)`; update affected constructors/tests. `CanConnect` mirrors `ConnectCommandHandler` target rules (discovered, not current, adjacent or backdoor) and does not include the `network.connect` capability gate. Do not change existing ordering, links, flags, commands, capability gates or snapshot format.
  - **Dependencies:** None.
  - **Ownership:** `NullByte.Core` (`Gameplay/Network/NetworkQueryResults.cs`, `NetworkHandlers.cs`); `NullByte.Core.Tests`.
  - **Acceptance criteria:** New fields are populated from server state; `CanConnect` matches handler acceptance for current, adjacent, backdoor, unreachable and undiscovered cases; existing overview consumers compile and behave unchanged; AC-03 satisfied.
  - **Verification:** Focused Core network tests, then `dotnet test NullByte.Core.Tests`.
  - **Documentation:** XML comments on the new fields; no living doc update required until Task 7.

- [x] **Task 2 — Port WPF-free network map models**
  - **Outcome:** Pure topology, filtering/sorting, layout, minimap and display models from `v0.8.5` are available to Presentation with the new `ServerId`/hostname contracts and are independently testable.
  - **Scope:** Port and adapt `NetworkTopology`, `NetworkMapFilter`, barycentre layout/stable ranks/tray, shortest paths/hops, node/connection/tray/minimap models and port-pip/ready rules. Use presentation-neutral types only. Do not reference `System.Windows`, Nodify, controls, `IGame`, commands or queries from these models.
  - **Dependencies:** Task 1 (new overview fields and `ServerId` data shape).
  - **Ownership:** `NullByte.Presentation` (`Interfaces/Enhanced/ViewModels/NetworkMap/` pure models); `NullByte.Presentation.Tests`.
  - **Acceptance criteria:** Defensive adjacency symmetrisation, deterministic tie-broken BFS, home-anchored BFS layers, stable barycentre ordering, unreachable tray with internal links, search, AND filters, all six sort modes, hops/path derivation and `Ports-ready` (0/0 never ready) behave as §4.3/§5.3/§5.4; models contain no WPF types.
  - **Verification:** Focused Presentation tests for topology, layout, filter/sort and port rules.
  - **Documentation:** None.

- [x] **Task 3 — Implement Network Map page state and lifecycle**
  - **Outcome:** An active Network Map view model loads topology only while active, applies guarded and coalesced refreshes, and exposes the shared page state for graph, list, minimap and camera/keyboard interaction; inspector details and Connect are added in Task 4.
  - **Scope:** Add `NetworkMapPageViewModel : EnhancedQueryPageViewModel` loading `GetNetworkOverviewQuery`; wire activation/deactivation, load coalescing, generation/runtime/deactivation/disposal guards, refresh triggers from §5.6, and runtime-replacement reset to defaults. Implement selection by `ServerId` with current-server fallback, search, filters, sort, view mode, reveal-on-select, `NEW` markers, graph/list/minimap projections, camera request state, keyboard direction traversal and effective-unlock view data. Keep inspector details (`GetServerDetailsQuery`) and Connect submission out of this task; do not add WPF/Nodify types to the view model. Add any minimal non-behavioral shared lifecycle/helper change only if required.
  - **Dependencies:** Tasks 1 and 2.
  - **Ownership:** `NullByte.Presentation` (Network Map view model); `NullByte.Presentation.Tests`.
  - **Acceptance criteria:** Activation queries only while active; a request during a load creates one follow-up; stale/deactivated/disposed/replaced results never apply; all specified events and current-server/discovered/unlock view changes refresh; runtime replacement clears selection/search/filters/sort/view mode/ranks/`NEW`/camera state and reloads; selection/search/filters/sort/reveal/`NEW`/layout/minimap/keyboard derivation behavior matches §5.2-§5.4; AC-04, AC-05 (model side), AC-06 (model side) and AC-09 (lifecycle side) are covered.
  - **Verification:** Focused `NullByte.Presentation.Tests` view-model tests using fake session/queued dispatcher.
  - **Documentation:** None.

- [x] **Task 4 — Add inspector details and Connect workflow**
  - **Outcome:** The inspector shows the added server-details block and Connect works end-to-end as `Actor.Ui` with capability gating, reasons, status and topology refresh.
  - **Scope:** On the Task 3 view model, load `GetServerDetailsQuery(selectedHostname)` asynchronously with request/generation/runtime guards, clear/loading/null states and no interference with legacy inspector data. Expose formatted details for money/max, security/min, required hacking level, difficulty, growth, RAM, supported/open/required ports, root/backdoor and discovered neighbours. Implement Connect enablement from `CanConnect` + non-current + effective `network.connect`, all disabled reasons, `ConnectCommand` submission as `Actor.Ui`, busy handling, `Connected to <hostname>.` success and Core rejection/exception status, and post-success refresh preserving selection. Add a small shared command-helper overload only if needed for custom success text.
  - **Dependencies:** Task 3 (sequential; same view model).
  - **Ownership:** `NullByte.Presentation` (Network Map view model, possibly `EnhancedQueryPageViewModel`); `NullByte.Presentation.Tests`.
  - **Acceptance criteria:** Details correspond only to the current inspected server; stale/null/failed details show the specified state while legacy inspector remains usable; Connect enablement and every reason match §5.5; only eligible Connect submits; success refreshes markers while preserving selection; rejection leaves state unchanged and shows Core's message; AC-07 (details side) and AC-08 satisfied.
  - **Verification:** Focused view-model tests for details success/stale/null, capability changes, all reasons, command actor/status/success/rejection/exception and refresh.
  - **Documentation:** None.

- [x] **Task 5 — Integrate the full-window shell destination**
  - **Outcome:** The Enhanced shell exposes Network Map only under its effective unlock, opens it as an exclusive full-window destination with the editor-style Back header and legacy counts, and closes/returns it correctly across shell lifecycle transitions.
  - **Scope:** Add the rail action and visibility from `tool.network-map`; add full-window active/return-target state to `EnhancedShellViewModel`/`EnhancedShellView`; host the page view at shell root outside the three-column layout; implement Back/fallback, refusal while blocking, close to Workspace/Terminal on blocking or new game, safe closure on interface switch, runtime replacement (stay open and reload if unlock remains, otherwise close), and disposal. Add the initial `NetworkMapPageView` shell/header skeleton (Back/breadcrumb/Network Map/counts and content host) without the full graph/list/inspector surfaces yet. Do not alter other page navigation or rail grouping.
  - **Dependencies:** Task 4 (view model ready).
  - **Ownership:** `NullByte.Presentation` (`EnhancedShellViewModel.cs`, `EnhancedShellView.xaml(.cs)`, `NetworkMapPageView` shell); `NullByte.Presentation.Tests`.
  - **Acceptance criteria:** Rail action appears/disappears with unlock without restart; opening hides rail/centre/Overview; Back restores the recorded page and state; stale return target falls back to Workspace/Terminal; blocking/new game/interface switch/runtime replacement/disposal follow §3.2-§3.3; AC-01 and AC-02 satisfied (excluding full visual surfaces).
  - **Verification:** Shell view-model/view tests for open/back/visibility, blocking, runtime replacement, new game, interface change and disposal.
  - **Documentation:** None.

- [x] **Task 6 — Build the full Network Map view and interactions**
  - **Outcome:** The complete legacy page surfaces and behaviors are rendered inside the full-window destination, including the added inspector details block and all restored legacy extras.
  - **Scope:** Add `Nodify` 7.3.0 and map Nodify resource keys into Enhanced theme resources. Complete `NetworkMapPageView.xaml(.cs)` with shared search/toggle toolbar, contextual graph/list toolbars, read-only Nodify Tactical Graph (nodes, bezier edges, tray decorator, graph minimap), virtualised Recon List (no outer `ScrollViewer`), shared inspector with legacy sections plus Details, list inspector mini-map, empty/zero-match states and footer/status. Implement view-only code-behind for Nodify gestures/camera requests (FIT/YOU/zoom/auto-fit suppression), focus movement, Ctrl+F/`/`/G/L/Esc/arrow/Enter shortcuts with typing guards, list selection sync/scroll-into-view, minimap sync and 1200x800 layout/scroll behavior. Keep view-model boundary WPF-free and render non-colour state encodings with existing theme brushes via `DynamicResource`.
  - **Dependencies:** Task 5 (shell host and page skeleton); Task 3/4 view-model APIs.
  - **Ownership:** `NullByte.Presentation` (`NullByte.Presentation.csproj`, Enhanced resource dictionaries, `Views/NetworkMap/`, page code-behind); `NullByte.Presentation.Tests`.
  - **Acceptance criteria:** All §5.1-§5.6 surface content and interactions are present; graph/list/minimap/keyboard/camera/`NEW`/path/dimming/details states match their sections; zero discovered/zero match/no selection states render correctly; all colours come from Enhanced theme/Nodify resource keys; page is usable at 1200x800; AC-05, AC-06, AC-07, AC-09 (UI side) and AC-10 satisfied; view/resource/binding tests pass.
  - **Verification:** View/resource/binding tests, page view-model tests, focused Presentation test runs; do not launch the WPF application.
  - **Documentation:** None (Task 7 owns docs).

- [x] **Task 7 — Update documentation and run full verification**
  - **Outcome:** Living documentation reflects the implemented page and the full solution is verified with no regressions or formatting issues.
  - **Scope:** Update `Docs/WPF.md` with the full-window Network Map destination, transport/header/Back behavior, legacy graph/list/inspector/minimap/keyboard/camera behavior, Core overview query fields and ownership boundaries. Fix any test/build/format issues discovered during full verification without expanding scope beyond §2 and §4. Update task checkboxes in this spec as work completes.
  - **Dependencies:** Tasks 1-6.
  - **Ownership:** `Docs/WPF.md`; solution-wide verification.
  - **Acceptance criteria:** Living docs match implemented behavior with no history or stale spec duplication; all acceptance criteria AC-01 through AC-11 are met; full build, test and format verification pass.
  - **Verification:** `dotnet restore NullByte.slnx`; `dotnet test NullByte.Presentation.Tests`; `dotnet test NullByte.Core.Tests`; `dotnet test NullByte.slnx`; `dotnet build NullByte.slnx`; `dotnet format NullByte.slnx --verify-no-changes --severity warn`. Report only commands actually run and their results.
  - **Documentation:** `Docs/WPF.md`; check off completed tasks in this spec.

## 9. Acceptance criteria

- **AC-01 (full-window shell):** When `tool.network-map` is effective, the rail shows Network Map; opening hides the rail/centre/Overview and shows the full-window page with the editor-style Back bar and legacy counts; Back returns to the recorded ordinary page with its state intact; a stale/unavailable return target falls back to Workspace/Terminal; opening is refused while blocking.
- **AC-02 (lifecycle/gating):** Unlock-based rail visibility updates live; closing on Back/blocking/interface change/new game/disposal stops loads and drops late results; runtime replacement clears page state and reloads while open, or closes to Workspace/Terminal when the unlock is gone; shell disposal disposes the page.
- **AC-03 (Core overview):** Discovered servers include sorted discovered links, current/root/backdoor flags, opened/required port counts and `CanConnect` exactly matching handler acceptance; existing overview consumers and all Core tests remain green without behavior change.
- **AC-04 (loads/refresh):** Activation loads only while active; at most one load runs with one coalesced follow-up; superseded/deactivated/disposed results never update state; every trigger in §5.6 refreshes topology and details as specified.
- **AC-05 (graph parity):** Graph uses home-anchored BFS layers, barycentre ordering with stable ranks, an unreachable tray with internal links, compact nodes with chips/pips/markers, path/dim edge states, pan/Ctrl-wheel/FIT/YOU/zoom/auto-fit/new-host affordance, search-to-locate, graph minimap and keyboard traversal exactly as §5.3.
- **AC-06 (list parity):** Recon List is virtualised with the specified columns and accessibility names; search, AND filters, all six sorts, hops/unreachable handling, keyboard flow, reveal-on-select and zero-match state match §5.4/§5.2.
- **AC-07 (selection/inspector):** Selection and view state persist by `ServerId` across refresh and view toggle; the inspector keeps the legacy blocks and adds the Details block loaded via `GetServerDetailsQuery` with stale-result protection, null handling and no blocking of legacy content; path/neighbour/dot clicks select; list mini-map and `NEW`/home/current markers behave as specified.
- **AC-08 (Connect):** Enablement follows `CanConnect`, non-current and effective `network.connect`; every disabled state explains itself in words; Connect submits `ConnectCommand` as `Actor.Ui`, reports success/rejection without optimistic mutation and refreshes markers while preserving selection.
- **AC-09 (states):** Zero discovered, zero match, no selection, unavailable details and runtime replacement states render the specified content and never expose stale data.
- **AC-10 (constraints):** The view model references no WPF/Nodify types; all page colours use Enhanced theme resources via `DynamicResource`; the layout remains usable at the 1200x800 minimum window; no new gameplay rules, commands, events, save/content changes, Classic changes or unrelated page regressions are introduced.
- **AC-11 (verification):** Core and Presentation tests cover the new contract, map models, page lifecycle/state/commands, shell integration and view bindings; `Docs/WPF.md` is updated; build, test and format verification pass.

## 10. Verification and documentation

- Add/adjust tests in `NullByte.Core.Tests` (`NetworkGameplayTests` and any targeted query tests) for the new overview fields and Connect eligibility.
- Add tests under `NullByte.Presentation.Tests` (for example `NetworkMap/` for topology/filter/page tests) covering the cases in AC-03 through AC-09, using existing `FakeGame`, dispatchers and session fakes; add shell tests for full-window open/Back, unlock visibility, blocking, runtime replacement, new game/interface change and disposal; add view/resource tests for header/back bar bindings, theme keys, list/minimap presence and 1200x800 usability.
- Keep deterministic tests with fake clocks/dispatchers and no wall-clock sleeps.
- Update `Docs/WPF.md` only when implementation lands, describing the full-window destination, page behavior, Core overview additions and ownership. Do not edit generated wiki output or add history to living docs.
- Do not launch the WPF application; visual inspection remains the user's responsibility.
- Run `dotnet restore NullByte.slnx`, affected tests first, then `dotnet test NullByte.slnx`, `dotnet build NullByte.slnx` and `dotnet format NullByte.slnx --verify-no-changes --severity warn`; report only commands actually run.

## 11. Open questions and risks

- **Risk — Nodify theme migration:** the rewrite's Enhanced theme currently uses a different resource-key set than `v0.8.5`; mapping Nodify keys must cover graph editor, connectors, connections, minimap and decorators without hard-coded dark colours.
- **Risk — full-window lifecycle:** the map adds a third full-window destination alongside Editor and System. Shell predicates for visibility, Back target, blocked state, runtime replacement and new-game/interface-change closure must be explicit and test-covered to avoid overlapping full-window states.
- **Risk — overview contract churn:** `NetworkServerSummaryQueryResult` is a positional record consumed by tests and scripting/terminal code. Appending fields with defaults/reworking construction must keep existing callers source-compatible and preserve non-map behavior.
- **Risk — graph scale and keyboard focus:** 100+ node graphs rely on FIT minimum zoom, search-to-locate, Recon List virtualization and explicit node focus movement; Nodify item containers and read-only gesture configuration need focused view tests.
- **Risk — inspector height:** adding the details block to the legacy inspector increases vertical demand at 1200x800; the inspector must scroll without clipping the 320 px column or breaking the legacy order.
