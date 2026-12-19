> **Historical record — implemented and not maintained.** This file preserves design rationale and acceptance history; consult `ARCHITECTURE.md`, `CODEBASE.md` and the implementation for current behavior.

# Network Map — Combined Tactical Graph / Recon List Specification

**Status:** Implemented (see §16 for the implementation record and amendments)
**Branch:** `feature/network-map-tactical-recon`
**Scope:** `NullByte.Presentation` only. No Core, Domain, Content, ScriptApi,
Scripting, or Infrastructure changes are proposed.

## 1. Background

The current Network Map page
(`NullByte.Presentation/Views/Workspace/NetworkMapPageView.xaml` with
`NullByte.Presentation/ViewModels/Workspace/NetworkMapPageViewModel.cs`) is a
scrollable `Canvas` of fixed 220px cards, BFS-layered from the home server,
joined by straight centre-to-centre lines. Each card shows hostname, current
location, and `Root access: True/False`, `Backdoor: True/False`, and port
counts as plain text.

It has no search, selection, pan/zoom, filtering, sorting, or keyboard
navigation. With dozens of discovered servers, finding or comparing a
specific server requires scrolling the canvas and reading near-identical
cards.

Two independent redesign proposals were prepared as interactive HTML
mockups:

- **Proposal A — Refined Tactical Graph (evolutionary).** Keeps the
  left-to-right BFS graph and its learned semantics (distance from home),
  but adds compact chip/pip nodes, curved edge-to-edge links, pan/zoom/fit,
  search-to-locate, selection with dimming and an animated shortest path, a
  legend/minimap, an isolated-server tray, and a detail area.
- **Proposal C — Data-First Recon Console.** Replaces the hero canvas with
  a searchable, filterable, sortable server list plus an inspector
  (neighbours, shortest-path breadcrumb) and a small mini-map inset.
  Keyboard- and screen-reader-friendly; scales best at large server counts.

This specification combines A and C into **one page with a view toggle**:
the graph and the list are two modes of the same page, sharing search,
selection, inspector, refresh lifecycle, and Connect behaviour.

## 2. Goals

1. Let the player answer, from one page, both *"where is everything and how
   do I get there?"* (graph) and *"where is X, do I have root there, and how
   far is it from me?"* (list/inspector).
2. Preserve context across views: toggling must not lose the player's
   place (selected server, search text, inspector contents).
3. Keep the existing lifecycle and gating: topology loads only while the
   page is active, refreshes are event-driven, and the page remains gated
   by the `network-map` program.
4. Add no new Core query, command, or persistence format. Derived data
   (hops, paths, neighbours, layout) is computed in Presentation from the
   immutable DTOs (`NetworkTopology`). Whether Connect is accepted is
   reported by Core as `NetworkServerSummaryView.CanConnect`, so the rule
   lives in one place; Presentation only explains the reason.
5. Provide non-colour encodings for every state (chips, pips, glyphs, text)
   so the UI remains readable in greyscale, in the Light theme, and to
   assistive technologies.

## 3. Non-goals

- No new Core/Domain/Content/ScriptApi contracts; no save-format change.
- No manual node dragging/pinning, force-directed layout, or persisted
  custom layouts.
- No persisting the active view mode, search text, filters, or selection
  across sessions in v1 (see §13).
- No silent multi-hop auto-travel: Connect steps at most one hop by
  explicit player action (single-hop Connect with a backdoor excepted,
  which Core already allows from anywhere).
- No use of `GetServerDetailsQuery` on this page (money/security/RAM is a
  different question, and it is one query per server).
- No display of undiscovered servers (the DTO does not provide them).
- No edge hover/click targets, edge labels, right-click menus, or
  server-type/factions decoration (not present in the DTO).
- No new refresh triggers beyond the existing location/discovery ones.

## 4. Data contract (existing, unchanged)

| Source | Fields used |
|---|---|
| `GetNetworkOverviewQuery` → `NetworkServerSummaryView` | `Id`, `Hostname`, `ConnectedDiscoveredServerIds`, `IsCurrent`, `HasRootAccess`, `HasBackdoor`, `OpenedPortCount`, `RequiredPortCount`, `CanConnect` |
| `GetPlayerProfileQuery` → `PlayerProfileView` | `HomeServerId` (graph root/fallback) |
| `GetProgramCatalogQuery` | ownership of program `network-map` (availability gate) |

Only discovered servers and discovered-to-discovered links are ever
loaded or shown, as today.

Derived in Presentation (on each load, O(V+E)):

- adjacency map (defensively symmetrised union of both directions);
- BFS distance (“hops”) and predecessor map from the **current** server —
  gives hop counts and the shortest path to any selected server;
- neighbour lists (hostname-sorted) for inspector chips;
- the reason text for Connect eligibility (Core reports `CanConnect` and re-validates authoritatively).

The current `NetworkMapNodeViewModel` record has no `Id`. The combined
design adds an internal, presentation-only `Id` (and split port counts
instead of the preformatted string). This record has no external consumers,
so this is not a contract change.

## 5. Page structure

One page, one view model. Layout (top to bottom):

1. **Header** — `NETWORK MAP`, subtitle, live counts
   (discovered / rooted / backdoored), current-server indicator.
2. **Shared toolbar** — search box (shared by both views; `Ctrl+F` focuses
   it) and the **view toggle**:
   `⊞ Tactical Graph [G] ⇄ ☰ Recon List [L]`.
3. **Contextual sub-toolbar** — only the active view's controls:
   - Graph: FIT, YOU (centre on current server), zoom − / % / +.
   - List: filter chips, sort selector, “showing X of Y”, Clear all.
4. **Main row** — active view surface (graph canvas *or* list) plus **one
   shared inspector** on the right. The inspector is Proposal A's detail
   bar promoted into Proposal C's side panel, so the Connect action lives
   in the same place in both views and never moves on toggle.
5. **Footer/status** — selected server, hops from current server, active
   view, and refresh/search state (reusing the existing `Status` pattern).

Defaults: the page opens in **Graph** view. `G`/`L` switch views and must
not fire while the user is typing in the search box or a select. The
toggle is per-visit in v1 (§13).

## 6. Shared state

A single `NetworkMapPageViewModel` owns all presentation state; the two views
are alternate presentations of it. The existing lifecycle is preserved
verbatim: `Activate()`/`Deactivate()` gating, `PlayerLocationChangedEvent`
and discovered-count subscriptions, refresh coalescing, dispatcher
marshalling, disposal, and the `network-map` capability check.

New shared state:

| State | Behaviour |
|---|---|
| `SelectedServerId` | Single source of truth. Graph node, list row, path hop, neighbour chip, and mini-map node all set/bound to it. Survives toggle, search edits, and refresh (re-resolved by `Guid` to the new node object). `null` = nothing selected (inspector shows the centre/current server or an empty placeholder, per §10). |
| Search text | Shared; filters the list and dims/locates in the graph. Survives toggle and refresh during the visit. |
| View mode (`IsListView`) | Presentation-only flag driving the toggle and contextual controls. Not persisted in v1. |
| Loaded graph | `AllServers` (everything, for counts/graph/mini-map) alongside the list's `VisibleServers` (filtered/sorted projection). |

Reveal-on-select: if a selection command targets a server currently
filtered out of the list (e.g. a neighbour chip or path hop), search and
filters are cleared (sort preserved) and the row is scrolled into view, so
the inspector and both views never disagree about what is selected.

## 7. View A — Tactical Graph

The hero surface, evolved rather than replaced:

- **Layout.** Keep BFS depth from `HomeServerId` (fallback: first
  discovered server, as today) as the semantic — horizontal layer = hops
  from home. Replace alphabetical within-layer ordering with 2–3
  barycentre sweeps (median neighbour position, hostname tie-break) to
  reduce edge crossings; centre each layer vertically on the world
  midline; keep a stable per-server rank across refreshes so the map does
  not reshuffle under the player (new nodes insert by barycentre and are
  tagged `NEW` until dismissed by refresh/selection).
- **Unreachable servers** (discovered, no path from home) go to a labelled
  dashed tray at the bottom of the canvas — never a fake extra BFS layer.
  Placement itself communicates “no route from home”.
- **Nodes** are compact (~160–190px wide) instead of 220px verbose cards:
  hostname, filled `ROOT` / `BD` chips vs. muted “no root / no backdoor”
  words, one square pip per required port plus numeric `n/m`, a `YOU`
  pill (with `⌂`-style home prefix where applicable) on the current
  server. Nodes are real `Button`s (keyboard-focusable).
- **Edges** are cubic beziers from node edge to node edge (control offset
  `max(48, |dx|/2)`), undirected, no arrowheads. Incident-to-current edges
  are thicker; the shortest path current → selected is animated dashed;
  unrelated nodes/edges dim to ~35% while a selection is active.
- **Camera.** Pan by drag / Space+drag (>4px drag suppresses node click);
  Ctrl+wheel zooms at the cursor (25–250%; `0` = FIT); FIT scales the
  whole world with margin. Auto-fit applies on first load and after
  discoveries **only while untouched**; any manual pan/zoom exits auto-fit
  for that activation (a “● N new hosts” affordance appears in the toolbar
  instead of the view jumping). `◎ YOU` / `F` centres the current node at
  the current zoom; travelling does not move the camera.
- **Search-to-locate.** Typing matches hostnames locally; Enter/click
  selects *and* centres. No match shows an explicit message.
- **Keyboard.** Arrows move selection by graph adjacency (within/across
  layers), `Enter` connects if eligible, `Esc` clears, `+`/`-` zoom,
  `F` focus-you. Traversal over DTO edges is presentation logic, computed
  in the VM.
- **Minimap** inset (bottom-right of the canvas) with viewport rectangle;
  click-to-centre in v1 (drag reuses pan math if wanted later).

## 8. View C — Recon List

- **Primary surface:** a vertically virtualised `ListBox` (existing
  `SelectableRowStyle` precedent from the Factions/Augmentations pages).
  It must not be wrapped in an outer `ScrollViewer`, or virtualisation is
  silently disabled. A view-local style adds a visible keyboard-focus
  border (the shared style sets `FocusVisualStyle=null`).
- **Columns:** host (with `>` gutter marker when selected), status
  (`HERE` pill for current), root (`ROOT`/`—`), backdoor (`BD`/`—`),
  ports (pips + `n/m` + `R` when ports-ready), hops-from-current
  (integer, `0` for current, `—` when unreachable, sorted last under
  Distance).
- **Search:** live case-insensitive substring match on hostname,
  synchronous (negligible at this scale; no debounce, no query).
- **Filters** (toggle chips, AND semantics): Reachable from current,
  Root, Backdoor, Ports-ready.
- **Sort:** *Distance from you* (default; hostname tie-break), Name,
  Root first, Backdoor first, Ports-ready first, Most neighbours.
  Defaulting to distance encodes the recon question (“what can I reach
  next?”) rather than alphabetical trivia.
- **Keyboard:** search box takes focus on load (justified code-behind
  focus behaviour); typing filters live; `↓` moves into the list;
  arrows/PgUp/PgDn/Home/End are native and drive selection (hence the
  inspector); `Esc` clears search and returns focus to the list; `/`
  refocuses search from anywhere on the page. Tab order: search → filter
  chips → sort → list → path/neighbour chips → Connect.
- **Mini-map inset** lives inside the shared inspector column (list view
  only; the graph view already has its canvas minimap). It reuses the
  existing home-BFS `CalculatePositions` layering verbatim — stable
  geography that must *not* re-layer from the current server, or the inset
  would jump around while travelling — scaled into the inset box, with
  the current node, selected node, and path-to-selected highlighted.

## 9. Shared inspector and Connect

Bound to `SelectedServer` in both views: hostname, `ROOT`/backdoor chips
and words, ports with pip bar and ready/not-ready wording, hops from the
current server, clickable shortest-path breadcrumb
(`you > … > selected`; clicking a hop selects it), and neighbour chips
(clicking selects; reveal-on-select per §6).

**Connect** submits the existing `ConnectCommand(hostname)` via
`session.Current.SubmitAsync(..., new Actor(ActorKind.Ui, ""))` — the
pattern already used by other Presentation view models.
`CapabilityActorPolicy` requires `network.connect` for any non-System
actor, and `ConnectCommandHandler` remains the authority (discovered +
adjacent-or-backdoored). Core reports the result per server as
`CanConnect`; Presentation only chooses the explanation:

- enabled iff Core reports `CanConnect` (selected ≠ current **and**
  (adjacent to current **or** target has a backdoor)); `Enter` in either view activates it when
  enabled and does nothing (focus retained, no dialog) otherwise;
- disabled always carries a reason string (“not adjacent and no backdoor
  — step via `<next hop>` first”, “you are already here”, “no discovered
  path”), never a bare grey button;
- rejection messages from Core are shown in the status/footer area; the
  map never throws (AGENTS.md rule: no throwing after mutation, ordinary
  rejection is a result).

On success the existing `PlayerLocationChangedEvent` subscription reloads
the map; selection stays on the same `Id`; YOU markers, hops, path, and
eligibility recompute in both views. No multi-hop auto-walk: a two-hop
target's button explains the next hop instead of silently travelling.

## 10. States and refresh behaviour

Existing triggers and lifecycle are retained verbatim: load while active;
refresh on player-location change and on discovered-server-count change;
no polling; no new triggers in v1 (gaining root/port state via the
terminal while the page is open was already not picked up live; the page
reloads on next `Activate()`).

| State | Behaviour |
|---|---|
| Locked (program not owned) | Existing message: “Purchase Network Map Software on the Dark Web to access this page.” Body replaced; toggle/inspector inert. |
| Zero discovered | “No servers have been discovered — use `scan` from a connected server.” Graph and list both show the empty state. |
| Zero search/filter matches (list) | List replaced by “No hosts match …” + Clear-all; inspector shows an empty placeholder; graph/minimap still show the full unfiltered topology. |
| No selection | Inspector shows the current/centre server. Graph has no dimming/path; list has no `>` row. |
| New discovery | Graph: stable-insert + `NEW` tag; list: appears in sort order. Status announces it. Camera does not jump unless still in untouched auto-fit. |
| Location change | YOU/HERE markers, hops, path, Connect eligibility recompute in both views; selection (by `Id`), search, filters, sort, active view, and graph camera are preserved. |
| Session replaced / disposed | Existing `CanApply` guards (`disposed`, `isActive`, `ReferenceEquals(game, session.Current)`) unchanged. |

## 11. Visual encoding (never colour alone)

| Signal | Encoding |
|---|---|
| Current server | Thick solid border **and** filled `YOU`/`HERE` pill **and** `◎`/`●` glyph |
| Home server | Outlined `HOME` pill with house icon (graph card), house icon (list/inspector), primary-text stroke (mini-maps), `· home` in the footer status |
| Selected | Dashed offset outline (graph) / `>` gutter + bold hostname (list); inspector is the selection |
| Keyboard focus | Dashed focus rectangle, distinct from hover (brightened border + hand cursor + tooltip) |
| Root access | Filled `ROOT` chip vs. muted “no root” / `—` |
| Backdoor | Filled `BD` chip vs. muted “no backdoor” / `—` |
| Ports | One pip per required port (filled = opened) **plus** numeric `n/m` always; `R`/READY only when `Opened == Required && Required > 0` (`0/0` never reads “ready”) |
| Hops/path | Integer hops everywhere; animated-dash path (graph) and clickable breadcrumb (inspector); spelled out in words in the footer/status |
| Connect-ready | Enabled Connect button (adjacent or backdoored); otherwise reason text |
| Unreachable from current/home | Dashed tray placement (graph) / `NO ROUTE` tag + `—` hops (list) |
| Newly discovered | `NEW` tag until dismissed |

All brushes via `DynamicResource` (`AccentBrush`, `PanelBorderBrush`,
`WarningBrush` already exist in both Dark and Light themes). No new theme
keys in v1; if a success tone distinct from accent is wanted later, add
paired Dark/Light keys. List rows carry `AutomationProperties.Name`
summaries (e.g. “meridian-bank, selected, no root, no backdoor, 4 of 5
ports, 2 hops from n00dles”) — cheap for the list, and the reason nodes in
the graph are real `Button`s rather than inert borders.

## 12. Implementation outline

Presentation-only; constructor signature `NetworkMapPageViewModel(IGameSession)`
unchanged, so `App.xaml.cs` registration and `ViewTemplates.xaml` need no
edits.

- **`NetworkMapPageViewModel.cs`** (~largest change): node/connection models
  become observable classes (`Id`, split port counts + pip flags,
  hops/path/neighbour derivations, `IsSelected`/`IsDimmed`/`IsNew`,
  connection `FromId`/`ToId`/`IsPath` + bezier control points or built
  `StreamGeometry`); add `SelectedServerId`/`SelectedServer`, search text
  + matches, filter/sort projection (`VisibleServers`), `IsListView` and
  the toggle command, `SelectServer`, hop/path computation, barycentre
  layout with stable ranks, and current-BFS path derivation. Activation
  gating, subscriptions, disposal, and refresh coalescing untouched.
- **`NetworkMapPageView.xaml`**: toolbar with toggle; contextual sub-toolbars;
  graph surface (clipped viewport hosting a transformed world `Grid`:
  legend overlay, node `Button` template, edge `Path`s, minimap) and list
  surface (`ListBox` with `SelectableRowStyle` + local focus fix) as
  alternate main-surface templates; one shared inspector. Single-use
  templates stay in the view's own resources per `WPF_CONVENTIONS.md`;
  theme brushes via `DynamicResource` only.
- **`NetworkMapPageView.xaml.cs`**: genuine view behaviour only — pan capture
  and drag-vs-click suppression (4px threshold), Ctrl+wheel zoom-at-cursor
  and FIT/centre math against actual size, minimap viewport sync,
  search-focus/`/` handling, `ScrollIntoView` for reveal-on-select.
- **Tests** (`NullByte.Presentation.Tests/NetworkMapPageViewModelTests.cs`;
  the existing three tests must pass, updated for any
  `Servers → VisibleServers` rename): deterministic barycentre ordering;
  isolated servers land in the tray, not a layer; hops/path/unreachable
  derivation; search/filter/sort semantics; toggle preserves selection,
  search, and filters; cross-view selection sync (graph select ↔ list
  row); reveal-on-select clears filters; Connect eligibility
  (adjacent/backdoored/neither/self/unreachable) and that Connect submits
  `ConnectCommand` (fake game captures `SubmitAsync`; success and
  rejection paths); stable node order across a second refresh; `NEW` flag
  lifecycle; locked/empty/no-results states. Naming per
  `MethodName_StateUnderTest_ExpectedBehavior`.
- **Docs:** update `ARCHITECTURE.md`/`ROADMAP.md`/`CODEBASE.md` only when
  implementation lands and behaviour is factual; record the
  combined-view decision in `DECISIONS.md` at implementation time.

**Effort:** ~3–4 focused days total (VM + both derivations ≈1.5d, XAML for
both surfaces + inspector ≈1d, pan/zoom/focus code-behind ≈0.5d, tests
≈0.5–1d) — less than building A and C separately (shared plumbing,
inspector, and lifecycle), more than either alone. Stageable: list view +
inspector first, graph evolution second, minimap/path animation last.

**Risks and mitigations:**

- *Large-network readability (graph):* FIT can shrink nodes unreadably at
  100+ hosts — clamp minimum zoom (“zoom in”, don't fit below 25%),
  search-to-locate and focus-you are the escape hatches; list view is the
  scalable surface by design.
- *Perf:* a few hundred `Button`/`Path` elements on a `Canvas` are fine in
  retained mode; no per-tick work is added. `ListBox` virtualisation works
  only if not wrapped in an outer `ScrollViewer`.
- *Hit-testing under transform:* standard WPF `RenderTransform` input
  handling is correct; the real hazard is pan-drag swallowing node clicks
  (handled by the drag threshold).
- *Two layouts to maintain:* accepted cost of the toggle; mitigated by the
  single shared VM/inspector and by keeping view-specific logic in XAML /
  justified code-behind only.
- *Shortcut conflicts:* `G`/`L`/`/` must not fire while typing; guard on
  focus target.

## 13. Decisions deferred (confirm before/at implementation)

1. Persist the last-used view mode (app setting) or always open in Graph?
   Proposed v1: always Graph; revisit with usage.
   **Resolved: always Graph in v1; the toggle is per-visit.**
2. Default sort/filter state on open (proposed: Distance sort, no filters,
   current server selected).
   **Resolved: Distance sort, no filters, current server selected on open.**
3. Tray-internal links: discovered-to-discovered links among unreachable
   servers are drawn inside the tray in the mockups — confirm this is the
   desired tray behaviour in tests.
   **Resolved: tray-internal links are drawn inside the tray.**

## 14. Acceptance criteria

- [ ] Toggle switches Graph ⇄ List preserving selection, search, filters,
      sort, and inspector contents; `G`/`L` work except while typing.
- [ ] Selecting in one view (node, row, path hop, neighbour chip, minimap
      dot) updates the other view, inspector, and footer immediately.
- [ ] Inspector shows correct root/backdoor/ports/hops/path/neighbours in
      both views; Connect is enabled exactly when adjacent-or-backdoored
      (and not self), submits `ConnectCommand`, shows Core rejections, and
      explains every disabled state in words.
- [ ] Graph: layers, barycentre ordering, stable ranks, tray, pan/zoom/FIT,
      search-to-locate, minimap, and keyboard adjacency navigation behave
      as §7; discovery/location changes never reset the camera or view.
- [ ] List: search, AND filters, all six sorts, hops incl. `—` for
      unreachable, ports-ready rule (§8), and full keyboard flow behave
      as §8; virtualisation not defeated by an outer `ScrollViewer`.
- [ ] Locked, zero-discovered, and zero-match states behave as §10 in both
      views.
- [ ] No Core/Domain/Content/ScriptApi/Scripting/Infrastructure references
      or contract changes; no polling; existing activation/disposal tests
      pass unchanged; new tests cover §12 behaviours.
- [ ] All states are distinguishable without colour (§11) in both themes.

## 15. Alternatives considered

- **A alone** — lowest risk, preserves the learned graph, but the canvas
  remains the only way to find/compare a server at scale.
- **C alone** — best scaling and accessibility, but breaks the “Network
  Map” spatial expectation; topology becomes a secondary inset.
- **B (radial ego-centric constellation)** — rings around the current
  server; the most game-native framing, but ring crowding at 100+ servers
  and centre≠location confusion made it the riskiest layout. Not combined
  here; its path/inspector ideas informed §9.
- **Two separate pages/VMs** — rejected: duplicated lifecycle, search, and
  selection state, and toggling navigation would lose context, which is
  the main benefit of the combined design.

## 16. Implementation record

Implemented as a **full-window shell page** (the Editor/System dialogue
temporary-page pattern with the shared Editor-style top bar and Back
navigation to the suspended workspace), rather than embedded in the
workspace content area as §5 sketches. Amendments to the proposal above:

- **Graph surface uses the Nodify library** (pinned 7.3.0, Presentation
  only) in its documented read-only gesture mode: pan, Ctrl+wheel
  zoom-at-cursor, FIT/YOU camera operations and the built-in minimap come
  from the editor; layout (barycentre layers, stable ranks, tray), keyboard
  adjacency traversal and camera auto-fit policy stay in the view model.
  Bezier edges attach to invisible left/right connectors on custom node
  templates; Nodify colour keys are mapped into the NullByte Dark/Light
  theme dictionaries so theme switching covers the graph.
- Nodes are real `Button`s hosted by Nodify item containers (dragging and
  connector editing unbound), satisfying §7's keyboard-focusable nodes.
- Arrow-key selection uses graph adjacency computed in the view model
  (Nodify's spatial keyboard navigation is unbound); Enter connects when
  eligible, Escape clears, F centres on the current server.
- Connect eligibility follows Core exactly (§9): a discovered backdoored
  server is connectable from anywhere, including when no path from the
  current server exists (the HTML mockup disabled that case).
- Search-to-locate: Enter in the search box selects the first match and
  centres it in the graph; a no-match hint appears beside the search box.
- Home marker (added after initial implementation): the authored home
  server, when discovered, carries the §11 house-icon distinction on cards,
  list rows, the inspector and both mini-maps. The layout-root fallback
  (first discovered server) is not marked.
