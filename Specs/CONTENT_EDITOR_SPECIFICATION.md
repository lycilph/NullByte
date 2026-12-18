# NullByte Content Editor — Specification

**Status:** Draft v0.5 — UI-first implementation plan agreed 2026-12-17; visual prototype phases U1–U4 accepted 2026-12-18. F1.1–F1.4 are complete, including runtime verification; F2 scope and acceptance breakdown agreed 2026-12-18; F2–F5 implementation remains pending.
Updated on `feature/content-editor-f2-spec` — F1.2 source resolution and working-copy foundation complete and runtime-verified; F1.3.1 package switching, F1.3.2 network catalogs, F1.3.3 detail editing and F1.3.4 JSON preview complete and runtime-verified; F1.4.1 validation, F1.4.2 Problems integration, F1.4.3 publishing, F1.4.4 external-change protection/Output and F1.4.5 shipped-network round-trip verification complete with CI and runtime verification. Malformed network content is handled as structured validation problems rather than crashing validation. F2 scope now explicitly covers complete type-specific overviews and detail editors for all ten v1 catalogs, including the network UI redesign; implementation remains pending.

**Hybrid in one line:** **B (Catalog Workbench)** is the foundation — dense
catalog tables + schema-driven detail editors + a Problems drawer;
**A (Graph Atlas)** is an editable graph view over the same working copy;
**C (Guided Studio)** supplies wizard flows for the two most important
creation tasks. This is an **author-facing tool for editing the authored
content in `Content/*.json`**. It is *not* the in-game script editor
(`EDITOR_SPECIFICATION.md`) and it never touches live game state.

Related documents: `ARCHITECTURE.md` (project boundaries), `CODEBASE.md`
(content providers/validators), `WPF_CONVENTIONS.md`, `DECISIONS.md`,
`M8_SPECIFICATION.md` (conditions/facts/capabilities vocabulary).

---

## 1. Purpose

Authored content today is edited as raw JSON under `Content/` and validated
only when the game (or a test) loads it. Relationships that matter most —
server connections, milestone→capability grants, fact→event triggers,
condition references — are scattered across eleven files and must be
cross-referenced by eye. The content editor replaces hand-editing JSON with:

1. a **catalog-first workspace** (Proposal B): searchable/sortable tables per
   content type, schema-driven detail forms with reference pickers,
   referenced-by lists, and one cross-file Problems list;
2. an **editable graph view** (Proposal A) over the same data: nodes and
   labeled edges for network, progression and narrative layers, with
   drop-and-wire creation and focus/backlink inspection;
3. **guided wizards** (Proposal C) for the highest-value creation flows —
   *add a server (+connection)* and *add a narrative event* — with clone
   defaults and a live, styled preview of the player-visible result.

Edits are **drafts in memory** until the author publishes; Publish validates
everything and writes the source files under `Content/` atomically.

## 2. Goals and non-goals

### Goals

1. Edit the v1 content slice (see §3, D4) without hand-writing JSON or ids.
2. Make relationships impossible to break silently: reference pickers only
   offer real ids; validators re-run on every edit; Publish is gated.
3. Give a whole-content overview in three forms: catalog health/coverage
   (B), graph topology (A), and per-file dirty/valid status.
4. Reuse the existing typed definitions and validators in
   `NullByte.Content` — the editor must never invent a parallel schema or
   validation rule set.
5. Provide facts and fact payload fields as read-only pickers sourced from
   the code-owned vocabulary (`IGameFactVocabulary`), never as free text
   where a picker is possible.

### Non-goals (v1)

- Editing `activities.json`, `balance.json`, `factions.json` or
  `augmentations.json` (later phase; v1 may list them read-only in the
  overview so the manifest is fully represented).
- A **milestone wizard**. Milestones are created/edited through the catalog
  detail form (with the typed condition builder) and the graph inspector.
  (Wizard flows are server creation and narrative-event creation only —
  §3, D3.)
- Bulk CSV import / spreadsheet editing (Proposal B's `create.html` idea),
  multi-row bulk edit beyond simple field sets, find-and-replace across
  files. Candidates for a later phase.
- Editing the manifest (`contentId`, file list). All v1 files are already
  declared in `Content/manifest.json`.
- Any integration with the live game: no game-owner thread, no Core command
  pipeline, no save-game access. The editor is offline authoring tooling.
- Collaborative/concurrent editing, branching, or a draft database.
- Authoring facts. Facts are code-owned (`NullByte.Domain/Facts` vocabulary,
  exposed via Core); the editor consumes them read-only.

## 3. Decisions already made

| # | Decision | Consequence |
|---|---|---|
| D1 | **Separate small WPF executable**, new project `NullByte.ContentEditor`. | Never ships to players; owns its own shell/theme/composition root. It is a dev tool that happens to be WPF, applying `WPF_CONVENTIONS.md` patterns (feature folders, MVVM) without referencing `NullByte.Presentation` (a `WinExe` cannot be referenced anyway). |
| D2 | **Drafts in memory; Publish writes the source `Content/*.json`.** | Load creates a working copy per file; edits never touch disk. Publish validates all dirty files, then writes each dirty file atomically (temp file + replace) through Infrastructure. The `Content/` copies under `bin/` output are **never** edited (see §9 source resolution). Git remains the undo/safety story for published changes; in-app undo covers the draft session. |
| D3 | **Wizards in v1: (1) add server + connection, (2) add narrative event.** | Everything else is created via catalog clone/detail forms or graph drop-and-wire. The event wizard includes the live preview pane; the server wizard includes wiring and a mini network preview. |
| D4 | **V1 slice: `network.json`, `progression.json`, `narrative/*`** (`events.json`, `discoveries.json`, `dialogue.json`, `images.json`); **graph fully editable in v1** for those layers. | Activities/balance/factions/augmentations are out of the editing slice. Within narrative, v1 editing depth is catalog + detail forms (scalar/text fields, reference pickers, condition builder, placeholder checking); full dialogue-tree canvas editing is out of scope (dialogue entries appear as graph nodes with field editing). |
| D5 | **B is the foundation; A is a view; C is flows.** | One working copy, three presentations. The graph is not a separate document model: nodes/edges are projections of the same drafts the tables edit, and wiring edits the same underlying definitions a table edit would. |

## 4. Current state this builds on (no schema changes)

- **Authored files** (`Content/`, resolved via `manifest.json` →
  `ContentManifestProvider.GetContentFilePath`): `network.json`,
  `progression.json`, `activities.json`, `balance.json`, `factions.json`,
  `augmentations.json`, `narrative/{events,discoveries,dialogue,images}.json`.
- **Typed definitions** (`NullByte.Content`): init-only `record`s (e.g.
  `ServerDefinition`, `MilestoneDefinition`; item types dropped the
  `Content` infix in the #262 vocabulary refactor, roots keep
  `*ContentDefinition`) — immutable, so the editor's mutable view models map
  to definitions on validate/publish. `progression.json`'s root is
  `ProgressionContentDefinition` (capabilities/systems/milestones/programs);
  the similarly named `ProgressionCatalogContentDefinition.cs` file holds
  the faction/augmentation roots and is out of the v1 slice.
- **Validators** to reuse as-is: `NetworkContentValidator`,
  `ProgressionContentValidator` / `ProgressionCatalogContentValidator`,
  `NarrativeContentValidator`, `ImageCatalogValidator`,
  `ConditionDefinitionValidator`, `ActivityCatalogContentValidator`,
  `BalanceConfigContentValidator`, plus Infrastructure's
  `FactPayloadFilterValidator` (internal to `NullByte.Infrastructure`; fact
  payload fields from `IGameFactVocabulary.GetPayloadFields`, operator/value
  compatibility). Validators return `(Code, Path, Message)` with no severity;
  the store maps them to error severity and stamps the owning content file.
- **Providers** (`NullByte.Infrastructure/Content/`):
  `NetworkContentProvider`, `ProgressionCatalogProvider`,
  `ProgramCatalogProvider`, `NarrativeCatalogProvider`,
  `ActivityCatalogProvider`, `BalanceConfigProvider`,
  `ContentManifestProvider`. These map definitions → Core DTOs and throw on
  invalid content; the editor needs the *definitions themselves*, so it
  loads through a new editor store (§5) rather than the runtime providers.
- **JSON conventions on disk:** files are camelCase, two-space indented.
  Runtime providers deserialize with `JsonSerializerDefaults.Web` +
  `PropertyNameCaseInsensitive` (not indented; read-only). Publish
  serialization is owned by the editor store: Web defaults +
  `WriteIndented`. Record declaration order differs from file order for
  some types (e.g. `ServerDefinition.IsHomeServer`), so a no-op publish can
  normalize formatting once — see the amended §10.

## 5. Architecture and boundaries

```text
NullByte.ContentEditor (new WinExe, net11.0-windows)
  Views/  ViewModels/  (catalog, detail, graph, wizards, problems)
  App.xaml(.cs) composition root (DI, theme, source resolution §9)
        │  references
        ├── NullByte.Infrastructure ── ContentEditing/ editor store (§5.1)
        └── NullByte.Content ── typed definitions + validators (read-only use)
  Must NOT reference: NullByte.Domain, NullByte.Core,
  NullByte.Presentation, NullByte.Scripting, NullByte.ScriptApi.
```

### 5.1 Infrastructure editor store

New folder `NullByte.Infrastructure/ContentEditing/` — the only component
that touches the file system:

- **Resolve + load:** locate the source content root (§9), read
  `manifest.json` via the existing `ContentManifestProvider`, deserialize
  the v1 files into their `NullByte.Content` definitions
  (`NetworkContentDefinition`, `ProgressionContentDefinition`, narrative
  definitions, …). `ContentManifestProvider` returns a Core DTO
  (`GameContentIdentity`); the store wraps it in its own DTO so no Core type
  crosses into the exe (§5.2). Parse failures are reported per file, not
  thrown past the store boundary.
- **Working copy:** returns the definitions; the exe wraps them in mutable
  view models. The store holds no edit state.
- **Validate:** run the existing Content validators plus
  `FactPayloadFilterValidator` (internal to Infrastructure, so the store
  calls it) and the editor-only coverage checks (§11). Validation covers
  the whole working copy — `NarrativeContentValidator` is cross-file —
  while Publish gating (§10) is per file. Results are structured
  `(code, file, path, message, severity)` objects shared by field errors,
  row badges and the Problems list.
- **Publish:** validate; for each dirty file serialize with the on-disk
  JSON conventions and write atomically (temp file in the same directory +
  `File.Move` replace). A file that fails validation blocks only itself —
  clean dirty files still publish (per-file atomicity, as in Proposal B).
- **Fact vocabulary read model:** expose fact ids + payload fields
  (name/type per fact, from `IGameFactVocabulary`) and the legal condition
  leaf types, as editor DTOs defined in Infrastructure — so the exe never
  references Core/Domain to build pickers or placeholder checks.

### 5.2 Why the exe references `NullByte.Content` directly

`NullByte.Presentation` must not depend on the Content layer
(`Architecture.Tests/LayerTests.Check_PresentationLayer_DoesNotDependOnInternalLayers`)
because the *game UI* consumes Core DTOs. This exe is not the game UI: its
entire job is authoring Content definitions. The rule for the new assembly
is therefore **added, not weakened**: `NullByte.ContentEditor` may depend
on `NullByte.Content` and `NullByte.Infrastructure`, and must not depend
on Domain, Core, Presentation, Scripting or ScriptApi. A
`ContentEditorAssemblyMarker` and a `Check_ContentEditorLayer_…` ArchUnitNET
test are part of Phase 1, and the decision is recorded in `DECISIONS.md`.
No existing rule changes.

### 5.3 Presentation (exe) structure

The visual prototype was intentionally built quickly to validate the
screens, and currently has substantial UI composition and interaction logic
in `App.xaml(.cs)` and `MainWindow.xaml(.cs)`. **That prototype structure
is not the architecture to extend.** F1.1 must establish the real
presentation architecture and move the existing screens onto it before
functional features are added.

Follow `WPF_CONVENTIONS.md` and standard WPF MVVM practices:

- `App.xaml(.cs)` is only the composition root: configure dependency
  injection, register application services and view models, configure
  application resources/theme, and start the shell. It must not contain
  feature workflows or content-editing logic.
- `ShellWindow.xaml` is the shell view and owns only the persistent window
  structure and shell-level visual composition. `ShellWindow.xaml.cs`
  should contain no application or feature logic; prefer an empty
  code-behind. Window-specific platform integration may be isolated behind
  a small adapter/behavior where required.
- Use CommunityToolkit.Mvvm for observable state, relay/async commands and
  validation integration. Views bind to view-model properties and commands;
  do not use XAML event handlers or code-behind to implement navigation,
  selection, search, editing, validation, drawer state or other workflows.
- Use view models for the shell and each feature/surface. Resolve views
  through explicit `DataTemplate` mappings or a small view locator; avoid
  constructing views from view models or embedding view types in feature
  logic.
- Keep feature code cohesive and separated by responsibility. The
  implementation should follow a structure along these lines (names may be
  refined during F1.1, but responsibilities and separation are required):

```text
NullByte.ContentEditor/
  App.xaml(.cs)                 # composition root only
  Views/
    Shell/
      ShellWindow.xaml          # shell layout only
    Workspace/
    Catalog/
      Servers/
      Connections/
    Problems/
    Overview/
    Publish/
  ViewModels/
    Shell/
    Workspace/
    Catalog/
      Servers/
      Connections/
    Problems/
    Overview/
    Publish/
  Services/
    Navigation/
    Dialogs/
    ContentRoot/
  Resources/
    DataTemplates/
    Styles/
```

- Keep editor application services behind interfaces where they cross
  feature/presentation boundaries (for example content-session/workspace,
  navigation, dialogs and content-root selection). Register concrete
  implementations in the composition root. Do not introduce an interface
  for every class without a meaningful substitution or boundary.
- View models must not perform file I/O, serialize content, call validators
  directly, or depend on WPF controls. They coordinate application-facing
  services and expose bindable state/commands. The Infrastructure store
  remains the only component that accesses content files; validation and
  serialization remain behind its service boundary.
- Use typed view models and existing `NullByte.Content` definitions; do
  not create a second mutable content schema. Draft editing must map to new
  immutable definition records at the application/service boundary.
- Use `INotifyDataErrorInfo` (or the established CommunityToolkit
  validation approach) for field errors, with the shared problem model as
  the source of truth. Keep selection, filters, sorting and drawer state in
  view models rather than controls.
- Keep view code-behind only for genuinely view-specific WPF concerns that
  cannot reasonably be expressed through bindings, commands, attached
  behaviors or reusable controls. Such code must not own business rules or
  mutate content definitions.
- **Shared theme/resources:** both `NullByte.Presentation` and
  `NullByte.ContentEditor` consume `NullByte.Wpf.Resources`. It owns the
  shared Dark/Light theme dictionaries, theme brush keys and genuinely
  reusable control styles. Both applications retain their own composition
  roots, application-specific resources, views and templates. The shared
  library must not reference either application or contain application/game
  logic. Theme-dependent properties use `DynamicResource`.
- MahApps-specific types remain inside the editor's presentation/dialog
  integration, per `WPF_CONVENTIONS.md`. AvalonEdit is used only if a
  raw-JSON preview pane needs it; the default JSON preview is read-only.

F1.1 must refactor the existing prototype into this structure without
changing the accepted visual design or removing any of the U-phase
surfaces.

### 5.4 Threading / runtime rules

None of the game runtime rules apply (no owner thread, no command
pipeline) — this is offline tooling. Rules that *do* apply: file I/O only
in Infrastructure; VMs never mutate definitions (they map to new definition
records on validate/publish); validation is synchronous and cheap at this
content scale (hundreds of items), debounced on edit if it ever measurably
lags; no `NullByte.Core` game-session access.

## 6. Foundation: catalog workspace (Proposal B)

Shell layout (single window):

```text
┌────────────────────────────────────────────────────────────────────┐
│ Header: content root · contentId/version · ●N drafts · [Publish]   │
├──────────┬────────────────────────────────────────────┬────────────┤
│ Catalogs │  Table (search/filter/sort, row badges)    │ Detail     │
│ network  │  ───────────────────────────────────────── │ form +     │
│ progress.│  Graph view replaces table when toggled    │ references │
│ narrative│                                            │ + backlinks│
├──────────┴────────────────────────────────────────────┴────────────┤
│ Problems (N) │ JSON preview │ Output            [drawer, splitter] │
└────────────────────────────────────────────────────────────────────┘
```

- **Catalogs (v1):** exactly ten editable content types, each with its own
  overview list and its own detail panel: Servers and Connections (network);
  Capabilities, Programs, Systems and Milestones (progression); Events,
  Discoveries, Dialogue entries and Images (narrative). The four later-phase
  catalogs — Activities, Balance, Factions and Augmentations — remain out of
  F2 and retain their existing read-only/overview treatment.
- **Type-specific overview lists:** each of the ten catalogs defines its own
  useful columns, row summary and type-specific filters. Do not route these
  catalogs through a generic overview with only a title or label changed.
  Illustrative columns include:
  - Servers: hostname, address/network identity, ports, required ports,
    connected status and validation/draft state.
  - Connections: source server, target server, connection type and
    validation/draft state.
  - Capabilities: id, display name/description summary and references or
    grants count.
  - Programs: id, name, cost and relevant capability/system relationships.
  - Systems: id, name and associated program/capability summary.
  - Milestones: id, name, condition summary, granted capabilities and
    fact trigger where applicable.
  - Events: id, trigger fact, filter summary and resulting discovery or
    narrative action.
  - Discoveries: id, title/name, prerequisites and related narrative entries.
  - Dialogue entries: id, speaker/title, act/category and choice/condition
    summary.
  - Images: id, asset/path, dimensions or presentation metadata and usage
    references.
  These are design guidance; final columns must reflect the actual typed
  definition fields and remain concise enough for a dense workbench.
- **Standard list interactions:** search, sorting, filtering, keyboard
  navigation and selection behavior are consistent across all ten lists.
  Search supports the identifying text/ids relevant to the type; sorting is
  available for appropriate displayed columns; filters are type-specific
  rather than forcing irrelevant facets onto every catalog. Preserve the
  established keyboard flows (`/` focuses search, ↑↓ navigates rows,
  Enter selects, and `Ctrl+K` opens the jump-to-id palette). Every row
  shows validation state and a draft/modified marker. Selecting a row opens
  that type's matching detail panel and keeps JSON preview/Problems
  navigation synchronized.
- **Type-specific detail panels:** each catalog has a dedicated detail
  experience designed around its definition shape. Organize fields into
  meaningful sections rather than one long undifferentiated form; sections
  may be collapsible when that improves navigation. Use typed controls,
  reference pickers and purpose-built editors for complex values. Do not
  substitute a generic JSON editor for required structured editing.
- **Network detail panels:** redesign both Servers and Connections panels
  while preserving all F1 editing behavior and supported fields. Server
  editing retains the existing numeric fields and range/cross-field checks
  (including `requiredPorts ≤ ports.Count`), port multi-select, validation
  feedback, Clone as new and working-copy integration. Connection editing
  retains typed endpoint pickers, endpoint validation, Clone as new and
  working-copy integration. The F2 work changes the presentation and
  organization, not the underlying content model or supported behavior.
- **Progression detail panels:** Capabilities, Programs, Systems and
  Milestones expose complete editing of their typed fields and relationships.
  Milestones include the full recursive AllOf/AnyOf/Not condition builder
  over the legal `ConditionDefinition` leaves
  (`CapabilityAvailable`, `MilestoneCompleted`, `ProgramOwned`,
  `DiscoveryRead`, `DialogueEntryCompleted`, `DialogueChoiceRecorded`),
  round-tripping the exact `NullByte.Content/Conditions` shapes.
- **Narrative detail panels:** Events, Discoveries, Dialogue entries and
  Images expose complete editing of their typed fields and relationships.
  This includes fact selection and payload-aware `filters[]` editing
  (field/operator/value constrained by the selected fact), narrative
  prerequisites and references, dialogue text/choices/metadata, and image
  asset/presentation metadata. Dialogue-tree canvas editing remains out of
  scope; complete catalog/detail editing of dialogue entry content is in
  scope.
- **Contextual cross-references:** where a content type participates in
  relationships, its detail panel shows useful inbound and outbound
  references, with navigation to the related item. For example, a
  capability shows milestones that grant it and conditions/programs that
  reference it; a server shows its connections; a fact-triggered event
  shows its fact and related discovery/narrative targets. Build these views
  from the active working copy so they reflect unsaved drafts. This extends
  the referenced-by index into a contextual relationship view, not merely
  a generic backlink count.
- **Complete editing scope:** F2 delivers functional editing for every
  field and nested structure in the ten in-scope content definitions,
  including the complex examples above. It is not a visual-only pass and
  must not leave required fields deferred to a later phase. Existing typed
  definitions and validators remain authoritative; do not introduce a
  parallel schema.
- **Referenced-by index:** maintain a reverse-reference index over the
  working copy and expose it contextually in applicable detail panels.
  Renaming an id must show its impact before publish; links navigate to the
  related catalog item and relevant field where possible.
- **Problems drawer:** one filterable cross-file list (severity, file,
  search) fed by the §5.1 validation results; each row jumps to the exact
  catalog row/field. The same results drive row badges and field
  `INotifyDataErrorInfo` errors.
- **Clone:** every applicable detail panel offers “Clone as new…” with
  slug/id generation and a live uniqueness check. Preserve the existing
  network clone behavior and provide equivalent type-appropriate creation
  paths for the remaining catalogs.

## 7. Editable graph view (Proposal A)

### 7.1 Canvas

**Decision (2026-12-16):** use **Nodify** (7.3.0, already referenced by
`NullByte.Presentation` for the read-only network map; the legacy
`Version0_8` content editor also used editable Nodify) instead of the custom
canvas originally proposed here: matrix pan/zoom, node visuals via data
templates keyed by item type, connectors/connections with midpoint labels.
The Phase 4 spike confirms editable drag/wire gestures before full
implementation. Node identity is `(content file area, item type, id)` —
ids are the stable key, so renames reattach by id where possible and
orphan the node otherwise.

- **Layers:** Network (servers + connections + ports/programs as minor
  nodes), Progression (milestones → grants → capabilities ← conditions →
  capabilities/milestones/programs), Narrative (facts → events →
  discoveries/dialogue), All. Facts render as dashed grey anchors:
  visible, selectable, never editable.
- **Edge kinds** are labeled and color-coded: `connected-to`, `grants`,
  `requires` (condition leaf), `triggered-by` (event/milestone factId),
  `references`, `prerequisite` n/a in v1 (augmentations out of slice).
- **Focus mode** dims everything outside the selected node's neighborhood;
  the inspector shows backlinks (“N things depend on this”).

### 7.2 Editing on the graph

- **Wire mode:** click source then target to create an edge; the edge kind
  is inferred from endpoint types and **must be confirmable/overridable**
  in the inspector before it lands in the draft (inference alone is a
  silent-wrong-JSON risk, per Proposal A). Deleting an edge deletes the
  underlying reference (connection row, grant id, condition leaf, …).
- **Drop-and-create:** “new node” palette per layer creates a draft item
  and opens its inspector (same fields as the catalog detail form);
  half-wired drafts are allowed in the working copy and surface as
  orphan/coverage warnings (§8), not as publish blockers by themselves.
- Graph and table edits are the same drafts: selecting a node offers
  “Open in catalog” and vice versa.

### 7.3 Layout persistence

Node positions are **editor-only state** and must never enter the shipped
JSON or the typed definitions. Positions persist in a sidecar file keyed
by `(layer, item type, id)`:

- Proposed default: `%LocalAppData%/NullByte/ContentEditor/graph-layout/<contentId>.json`
  (per-machine, per-author; never copied to output, never in `Content/`).
- New nodes get algorithm-placed positions (clustered by layer: layered
  left-to-right for progression, neighborhood-seeded for servers) and are
  stable thereafter; layout never reshuffles existing nodes on load.
- The sidecar location is flagged for confirmation in §12 (alternative:
  a committed `.content-editor/layout.json` beside `Content/`).

## 8. Wizards and preview (Proposal C)

### 8.1 Wizard: add a server (+connection)

Template/clone/manual start → hostname (slug + uniqueness) → numeric
tuning (money curve, difficulty/security, hacking level, growth, RAM,
ports, requiredPorts with cross-checks) → starting/root/home flags →
**wiring**: pick existing neighbour(s); preview shows the server joining
the network graph and an `analyze`-style summary. Writes one `servers[]`
entry and `connections[]` entries into the `network.json` draft.

### 8.2 Wizard: add a narrative event

Pick template (system notification, discovery prompt, dialogue-adjacent
event) → fact picker with payload fields → optional `filters[]` rows
(field/operator/value constrained per fact) → act/category/deliveryScope →
message text with **placeholder checking against the fact's payload
fields** (unknown `{placeholders}` are errors; known ones render with
sample values) → **live preview pane** styled like the game's terminal
transcript / journal entry, updating as fields change → review/impact →
stage into the `events.json` draft. The preview is a faithful *styling*
mock rendered from the draft + sample payload in the exe — labelled
approximate; a shared renderer with the game is a later investment (§12).

### 8.3 Shared wizard rules

Autosaved drafts (in-memory + crash-safe sidecar under the §7.3 app-data
folder), visible undo, impact strip (“stages: 1 server, 2 connections”),
“Advanced” expanders exposing the raw fields per step, and a final review
step that runs the §5.1 validators before staging. Publishing is always
the shell-level Publish (§10), never a wizard-local write. A new
**capability** authored here (not creatable by either v1 wizard — only via
catalog/graph) gets an explicit “authored data only until Core wires a
verb” warning; the event wizard never implies playability.

## 9. Source content resolution

The exe must edit the **source** `Content/` folder, never build output.
Resolution order:

1. `--content <path>` command-line argument;
2. path saved in the exe's app-data settings (set via folder picker);
3. walk up from the exe directory, then from the current directory,
   looking for a `Content/manifest.json` whose `contentId` is
   `nullbyte.default`;
4. folder-picker prompt on first run.

If the resolved directory is inside a `bin/` output tree, the exe warns
and requires the source folder instead of silently editing build output.
The resolved root, contentId and contentVersion are shown in the header
and re-checked on Publish (manifest changed on disk → reload prompt).

## 10. Drafts, validation, Publish

- **Working copy:** per-file definition graphs + dirty flags (file-level
  and item-level). Discard per file or all.
- **Validation** runs on load and on every edit (debounced): existing
  Content validators (errors) + editor coverage checks (§11). Results are
  the single source for badges, field errors and the Problems list.
- **Publish:** blocked while any *error*-severity problem exists in a
  dirty file (the blocked file is named; other dirty files may still
  publish). Warnings require explicit acknowledgement on the publish
  surface. Writes are per-file atomic (temp + replace); on success the
  file's dirty flags clear. Validation covers the whole working copy (§5.1);
  Publish gating remains per file.
- **No-op guarantee (amended 2026-12-16):** record declaration order
  differs from file order for some types (§4), so byte-stable round-trip
  of the shipped files is unattainable with plain serialization. Accepted
  instead: a no-op publish produces **no semantic diff** (re-loading the
  published files yields equal definitions), and the first publish of a
  file may normalize formatting once — after which unchanged content is
  byte-stable. Both halves are tests (§13), first quantified by the
  Phase 1 round-trip spike against the real shipped `network.json`.
- Manifest is never written by v1.

## 11. Editor-only coverage checks (beyond the Content validators)

Computed over the working copy; severities are proposal defaults to review
in Phase 2:

| Check | Severity | Notes |
|---|---|---|
| Server unreachable from `home` (BFS over connections) | Warning | Draft servers start here. |
| Capability never granted (no milestone/program grants it) | Warning | `initiallyAvailable` capabilities exempt. |
| Milestone grants `[]` | Warning | Several shipped milestones do this intentionally — acknowledgement is the point. |
| Self-gating milestone (condition requires a capability only it grants) | Error | Reachability cycle; Proposal A's seeded fault. |
| Event/milestone `factId` with no payload match for message placeholders | Error | Placeholders ⊆ payload fields (§8.2). |
| Dangling references (condition leaves, grants, event ids, dialogue ids) | Error | Mostly un-typeable via pickers; still validated. |
| Duplicate ids within a type | Error | Validators cover most; checked again across drafts. |
| Facts with neither event nor milestone listener | Info | Vocabulary facts need not all be consumed. |
| Orphan nodes in v1 slice (no inbound/outbound refs, not an anchor) | Info/Warning | “Intentional” flag on anchors (facts, `home`) suppresses noise. |

Validator-originated errors keep the Content validators' own codes/paths;
editor checks get distinct codes (mockup ranges NB2xxx/NB5xxx are
placeholders until implementation).

## 12. Implementation plan and progress

Implementation is deliberately **UI-first**. The first deliverable is a
visually faithful WPF prototype of the mockup in
`proposal-combined-hybrid/`, using the game's shared visual resources.
The editor UI is built with representative presentation-only data before
the content store, validation or publishing workflows are implemented.
This lets the layout and visual language be reviewed and accepted without
coupling early design decisions to the eventual content model.

Track progress here. Mark an item complete only after its stated
deliverable has been reviewed; implementation takes place on a dedicated
feature branch created from this documentation branch.

### Phase U1 — shared WPF visual foundation

- [x] Create `NullByte.Wpf.Resources` as a WPF resource class library.
- [x] Move the existing game's Dark/Light theme dictionaries and shared
  brushes into the library without changing their visual values.
- [x] Move common Buttons, Panels and Typography styles; add shared
  Inputs/Tables styles only where there is a genuine common definition.
- [x] Keep Nodify-specific resource dependencies correctly scoped to the
  applications that use them.
- [x] Update `NullByte.Presentation` to consume the shared dictionaries;
  remove duplicated shared resources from the game project.
- [x] Verify the game remains visually unchanged, including theme switching
  and existing Nodify surfaces.
- [x] Add the library to `NullByte.slnx` and verify project boundaries.
- [x] Create the `NullByte.ContentEditor` WPF executable with its own
  composition root, loading the shared resources and the same themes.
- [x] Verify both applications build and launch.

**Exit criteria:** both applications use the shared resource library; the
game has no unintended visual changes; the editor launches with the shared
theme. No content editing or persistence functionality is required.

**Accepted:** 2026-12-17 on `feature/content-editor-wpf-ui`. The user verified
the game remained visually unchanged and the editor launched correctly with
the shared theme. CI run [#6027](https://github.com/lycilph/NullByte/actions/runs/50140673126) passed.

### Phase U2 — catalog workspace visual prototype

- [x] Implement the editor window and persistent header/navigation shell.
- [x] Implement the resizable three-column workspace: catalog rail, central
  content area and detail inspector, with sensible minimum sizes.
- [x] Implement catalog navigation groups and representative selection.
- [x] Implement a dense catalog table with representative columns, search,
  sorting, row selection, draft markers and validation badges.
- [x] Implement the detail inspector with representative fields,
  references/backlinks and validation presentation.
- [x] Implement the resizable bottom drawer with Problems, JSON and Output
  tabs and representative content.
- [x] Add presentation-only models and sample data; do not introduce a
  parallel content schema or begin the Infrastructure store.
- [x] Implement key visual interactions and shell keyboard affordances
  where practical (`Ctrl+K`, `/`, Escape).
- [x] Compare the running WPF workspace with
  `proposal-combined-hybrid/workspace.html` at equivalent window sizes;
  refine proportions, density, typography, spacing and status treatments.

**Exit criteria:** the running workspace is close enough to the HTML mockup
for a user visual review. Selection, resizing and sample-data presentation
work; content files remain untouched.

**Accepted:** 2026-12-17 on `feature/content-editor-wpf-ui`. The user
reviewed the running editor and accepted the workspace, including the
game-matched Metro title bar and window-command buttons. The prototype
remains presentation-only; no content files or persistence workflows were
changed. CI run [#50148327385](https://github.com/lycilph/NullByte/actions/runs/50148327385) passed.

### Phase U3 — remaining mockup surfaces

- [x] Implement the Graph Atlas shell and representative Nodify graph.
- [x] Implement graph layer selection, node selection and inspector visuals.
- [x] Implement the server wizard's steps and representative network preview.
- [x] Implement the narrative event wizard and styled terminal/journal preview.
- [x] Implement the content Overview surface.
- [x] Implement the Publish/diff/validation-gate surface.
- [x] Implement the Wizards directory with functional wizard cards and
  clearly identified planned wizard cards.
- [x] Add navigation sections for all current content files, with suitable
  read-only treatment for manifest metadata and settings.
- [x] Implement consistent tab navigation, breadcrumbs and header actions
  across the surfaces.
- [x] Implement the collapsible bottom drawer and representative Problems,
  JSON and Output tabs.
- [x] Refine workspace panel spacing, splitter dimensions, details-panel
  treatment, card spacing and page-width constraints.
- [x] Compare the WPF surfaces with their corresponding HTML mockups and
  refine the visual presentation.

**Exit criteria:** every principal page in `proposal-combined-hybrid/` has
a WPF visual counterpart. The Graph Atlas, wizards, directory, Overview and
Publish surfaces are present; graph editing, content mutation and publishing
remain simulated. Planned wizard cards are intentionally non-interactive.

**Accepted:** 2026-12-18 on `feature/content-editor-wpf-ui`. The user
visually reviewed and accepted the current U3 implementation, including the
Graph Atlas, Wizards directory and wizard flows, Overview, Publish, content
navigation, collapsible drawer and workspace refinements. All U3 deliverables
remain presentation-only.

### Phase U4 — visual acceptance and refinement

- [x] Review all principal screens against the HTML mockup at equivalent
  window sizes: Workspace, Graph Atlas, Wizards directory, Server wizard,
  Narrative event wizard, Overview and Publish.
- [x] Verify Dark and Light theme presentation across the screens.
- [x] Verify resizing, minimum window behaviour, high-DPI scaling and
  content clipping.
- [x] Verify workspace splitter behaviour and bottom-drawer resizing and
  collapse.
- [x] Check for unwanted scrollbars, horizontal overflow and content
  extending beyond the available window width.
- [x] Audit keyboard navigation, focus visuals and overlay dismissal.
- [x] Verify visible controls behave consistently with their prototype
  status; planned wizard cards are clearly non-interactive.
- [x] Verify titlebar, window controls and the Content Editor application
  icon.
- [x] Verify shared resource changes have not altered the game's appearance.
- [x] Record visual acceptance and the boundary between the UI prototype
  and subsequent functional implementation.

**Exit criteria:** the WPF visual prototype is explicitly accepted. Any
remaining differences or deferred details are recorded before functional
work begins.

**Accepted:** 2026-12-18 on `feature/content-editor-wpf-ui`. The user
confirmed that the visual review was complete and accepted the current
state. U4 is closed; functional content-editor implementation may proceed
under F1–F5. No functional editing, persistence or publishing behaviour is
implied by this visual acceptance.

### Phase F1–F5 — functional implementation (after visual acceptance)

The original functional sequence remains in force after U4. F1 is divided
into four reviewable increments; the first is an explicit architecture
reset, not an extension of the current code-behind prototype.

#### F1.1 — establish the editor MVVM architecture

**Completed — 2026-12-18** on `feature/content-editor-f1-1-mvvm`.

- [x] Reviewed the prototype responsibilities previously concentrated in App
  and MainWindow.
- [x] Added CommunityToolkit.Mvvm and Microsoft.Extensions.DependencyInjection.
- [x] Removed StartupUri; App configures DI, resolves the shell and owns the
  service-provider lifetime.
- [x] Renamed MainWindow to ShellWindow. ShellWindow code-behind is limited
  to WPF initialization and DataContext assignment.
- [x] Added ShellViewModel and an injected navigation service. The shell
  selects an active feature view model and uses implicit DataTemplates for
  view resolution.
- [x] Extracted Workspace into WorkspaceView/WorkspaceViewModel; catalog
  data, search/filter, selection and detail presentation are view-model
  state. Its code-behind is limited to WPF keyboard-focus integration;
  splitter sizing is expressed in XAML.
- [x] Extracted Graph into GraphAtlasView/GraphViewModel; graph data,
  selection and layer visibility are view-model state. The view retains
  Nodify viewport integration.
- [x] Extracted Wizards into a feature view and view models. Dedicated
  ServerWizardViewModel and EventWizardViewModel own form values, step
  navigation, generated previews and event placeholder validation. Controls
  bind to workflow state and commands; remaining code-behind builds and
  arranges WPF controls and synchronizes presentation-only visibility and
  validation styling.
- [x] Extracted Overview and Publish into feature-specific views and view
  models, with DataTemplate resolution. Overview remains static illustrative
  content. PublishViewModel owns the prototype's acknowledgement flags,
  gate status/severity and simulation command/result; PublishView binds to
  that state. The simulation explicitly does not write files; real publishing
  remains in F1.4.
- [x] Extracted the bottom drawer into DrawerView/DrawerViewModel; its
  expansion, tab selection and workspace JSON preview binding are no longer
  shell state.
- [x] Added navigation and dialog service boundaries and registered them
  through dependency injection.
- [x] Added presentation tests for shell navigation, drawer commands,
  wizard routing and state, workspace/graph state, publish gate/simulation,
  and the no-WPF-controls view-model architecture rule.
- [x] Reviewed the remaining code-behind boundaries: Workspace retains
  keyboard-focus integration; Graph retains Nodify viewport integration;
  wizard code-behind is limited to control construction and presentation
  synchronization. No feature workflow remains in ShellWindow code-behind.
- [x] Completed visual regression review of the accepted U1–U4 surfaces;
  the user reviewed and accepted the refactored appearance.
- [x] Passed repository CI on the final implementation commit
  (`92f2a39c9eabc21b8bbd29fade6c07f1203e6b0f`): formatting, solution build
  and tests all succeeded.

**Exit criteria — met:** App is the composition root; ShellWindow is a shell
view; feature surfaces have separated views and view models; feature
workflows and state are represented by testable view models/services;
remaining code-behind is limited to WPF-specific presentation integration;
and the accepted visual design is preserved.

#### F1.2 — source resolution, store and working-copy foundation

**Completed — 2026-12-18** on `feature/content-editor-f1-2-store`.

- [x] Implemented the Infrastructure editor store and source resolution
  (§5.1, §9).
- [x] Implemented command-line, saved-setting, automatic-discovery and
  first-run folder-picker resolution in the specified order.
- [x] Persisted and displayed the selected content root and content identity.
- [x] Loaded and deserialized the v1 content files, reporting parse/load
  errors per file.
- [x] Introduced the shared content-session service and working-copy model,
  with file/item dirty tracking and discard operations.
- [x] Kept edits in memory; no editor action writes to source files.
- [x] Added the architecture marker and rules described in §5.2.
- [x] Added the standalone `Content.Sample` package with representative
  network, progression and narrative content for editor development.
- [x] Passed runtime verification: the user confirmed source selection,
  content identity/status and loading behaviour work as expected.
- [x] Passed repository CI on the sample-package implementation commit
  (`2e4f9d29e2e2c8deef4b917e0085fd4381351058`): formatting, build and tests
  all succeeded (CI run
  [#6223](https://github.com/lycilph/NullByte/actions/runs/50290251269)).

**Exit criteria — met:** the editor loads the repository's real source
content, shows its identity/root, and can hold a dirty working copy without
modifying disk. Invalid individual files are reported without crashing the
editor.

#### F1.3 — functional network catalog, detail editing and package switching

##### F1.3.1 — package switching

**Complete — CI passed and runtime-verified by the user.**

- [x] Add an explicit **Open Content Package** workflow, selecting a
  `manifest.json` file rather than an arbitrary content file.
- [x] Resolve the package root from the selected manifest's directory and
  load the manifest plus its declared content files through the existing
  Infrastructure store.
- [x] Switch the active session, content identity/root and catalog data only
  after the new package has loaded successfully. If loading fails, retain the
  current package and report the failure.
- [x] If the current working copy is dirty, require an explicit choice:
  **Discard Changes and Open** or **Cancel**. Do not silently discard
  drafts; Save is not offered because publishing belongs to F1.4.
- [x] Persist the newly selected package root so it is used on the next
  launch, while retaining the existing CLI/saved-setting/discovery/picker
  precedence.
- [x] Add unit coverage for manifest selection, successful switching,
  failed-load preservation and dirty-session confirmation.

##### F1.3.2 — network catalog data

**Complete — CI passed and runtime-verified by the user.**

- [x] Replace network sample data with actual `network.json` definitions
  from the active package's in-memory working copy.
- [x] Implement server and connection catalog rows with search, selection,
  server facets (home, ports, connected/orphaned, drafts and invalid) and
  connection draft/invalid facets.
- [x] Implement sorting by server hostname, money, difficulty, hacking level
  and RAM, and by connection endpoint.
- [x] Display per-item draft and canonical `NetworkContentValidator`
  validation indicators in the catalog.
- [x] Refresh network catalogs when the active content session changes.
- [x] Keep all non-network catalogs explicitly labelled as presentation-only
  until their assigned phase.

##### F1.3.3 — detail editing and working-copy integration

**Complete — CI passed and runtime-verified by the user.**

- [x] Implement server and connection detail editing for the supported
  network fields, with edits applied to immutable definitions in the shared
  working copy.
- [x] Implement typed connection endpoint pickers backed by the active
  package's server definitions; server choices refresh after hostname edits.
- [x] Implement Clone as new for servers and connections. Server clones
  receive a slug-derived unique hostname and start without home/root flags;
  connection clones select an unused endpoint pair.
- [x] Check hostname uniqueness and connection endpoint validity while
  editing, and surface edit feedback in the detail inspector.
- [x] Keep edits in the shared in-memory working copy; detail editors never
  write source files.

##### F1.3.4 — JSON preview and integration

**Complete — CI passed and runtime-verified by the user.**

- [x] Connect the JSON preview to the selected server or connection in the
  current working copy, using readable Web-default JSON with two-space indentation.
- [x] Keep catalog selection, detail selection and preview synchronized
  across package switches and edits; refresh the preview after in-memory edits.
- [x] Clearly label whether the preview is an unpublished working-copy draft
  or an unchanged definition from the active package; state that source files
  remain unchanged.

**Exit criteria:** authors can open and switch content packages through
their manifests, with failed loads preserving the current session and dirty
drafts protected by explicit confirmation. They can inspect and edit
servers and connections in the in-memory working copy; edits are reflected
consistently in the catalog, detail inspector and JSON preview, with no
disk writes.

#### F1.4 — validation, Problems, publishing and phase close

F1.4 completes the safe editing lifecycle for the network catalog. Its
validation and publishing services must be reusable by the progression and
narrative catalogs in later phases, but F1.4 only integrates the network
slice. Cross-layer coverage checks and validators for progression/narrative
remain assigned to F2/F3.

**Implementation decisions:**

- Validate the active working copy on package load and after edits, using
  the canonical `NetworkContentValidator`; validation stays behind the
  Infrastructure/service boundary.
- Use one structured problem model as the source of truth for field errors,
  catalog badges and the Problems drawer. Each problem carries severity,
  code, file, item identity where available, property path and message.
- Publish dirty files independently. Errors block their owning file;
  warnings require acknowledgement for the current validation result;
  valid dirty files may publish even when another dirty file is blocked.
- Serialize with Web defaults and two-space indentation. Write through a
  temporary file in the same directory and atomically replace the source.
  Clear dirty state only after that file has been successfully replaced.
- Before publishing, verify both the manifest identity/version and the
  original on-disk contents of every dirty file. If either has changed
  externally, do not overwrite; report a conflict and require reload.
- Warning acknowledgement is scoped to the current validation result and
  must be renewed if edits change that result.
- Output is an operation log for load, validation and publish activity; it
  complements rather than duplicates the Problems list.
- Preserve the §10 round-trip contract: first publish may normalize bytes,
  reload must produce semantically equal definitions, and the next unchanged
  publish must be byte-stable.

##### F1.4.1 — validation service and shared problem model

**Complete — CI passed and runtime-verified by the user.**

- [x] Expose structured network validation problems through the content
  session/service boundary without exposing validator implementation to
  view models.
- [x] Validate the loaded network definition when a package opens and
  revalidate after working-copy edits.
- [x] Include severity, code, file, item identity where available, field
  path and message in each problem.
- [x] Keep validation results synchronized with the current package and
  working-copy revision; discard stale results after package switches.
- [x] Add focused Infrastructure and service tests for valid content,
  invalid content, edit revalidation and package switching.

##### F1.4.2 — Problems and editor integration

**Complete — CI passed and runtime-verified by the user.**

- [x] Bind the Problems drawer to the shared problem collection and refresh
  it when the active package or working copy changes.
- [x] Support filtering/grouping by severity and useful problem summaries.
- [x] Selecting a problem navigates to its catalog item and relevant field
  where the field is represented by the editor.
- [x] Verify fixing an issue updates the shared Problems surface.
- [x] Add view-model tests for problem projection, selection and navigation.
- [x] Keep non-network catalog surfaces explicitly presentation-only until
  their later implementation phases.

##### F1.4.3 — publishing and serialization

**Complete — CI passed and runtime-verified by the user.**

- [x] Replace the simulated Publish action with the real Infrastructure
  publishing workflow.
- [x] Publish only dirty files; block a file with errors while allowing
  other valid dirty files to publish independently.
- [x] Require warning acknowledgement for the current validation result;
  invalidate acknowledgement when relevant edits change that result.
- [x] Serialize with Web defaults and two-space indentation, writing to a
  same-directory temporary file before replacement.
- [x] Clear file/item dirty state only after successful replacement; retain
  the working copy and dirty state on failure.
- [x] Report per-file published, blocked, conflict and failed outcomes.
- [x] Add tests for gating, independent file outcomes, warning acknowledgement,
  temporary-file cleanup and write-failure recovery.

##### F1.4.4 — external-change protection and Output

**Complete — CI passed and runtime-verified by the user.**

- [x] Verify manifest content identity, version and declared file paths
  before publishing.
- [x] Compare each dirty source file with its originally loaded content
  fingerprint to detect external edits even when the manifest is unchanged.
- [x] On a conflict, do not overwrite; report the conflict and require
  package reload before another publish attempt.
- [x] Implement Output drawer entries for package load, validation and
  publish activity, including failures and conflicts.
- [x] Add deterministic tests for manifest changes, source-file conflicts,
  reload recovery and Output updates.

##### F1.4.5 — round-trip verification and F1 close

**Complete — CI passed and runtime-verified by the user.**

- [x] Verify no-op publish reloads to semantically equal definitions through an automated round-trip test using the shipped package.
- [x] Verify the first publish may normalize formatting and the second
  unchanged publish produces identical bytes.
- [x] Verify the real shipped `network.json` through the round-trip test (using a temporary copy; repository content is not modified).
- [x] Complete runtime verification of the author-facing validation and
  publishing workflow, including warning acknowledgement and external-change
  protection (user-confirmed 2026-12-18).
- [x] Complete repository CI validation, including restore/build/test/format
  checks (latest CI run #6361 passed, including malformed-data hardening).
- [x] Complete runtime verification of F1.3 package switching, catalog/detail
  editing and JSON preview (user-confirmed 2026-12-18).
- [x] Review the F1.4 acceptance criteria; F1.4 is complete.

**Exit criteria:** the network catalog supports a complete safe
load-edit-validate-publish workflow against source `network.json`. Invalid
network drafts cannot publish; valid dirty files publish atomically;
warnings and external changes are handled explicitly; failures preserve
drafts; and all applicable F1 acceptance criteria pass.

#### F2 — type-specific catalog overviews and detail editors

F2 delivers the complete catalog-workbench editing experience for all ten
v1 content types defined in §6. Each type has a dedicated centre-column
overview list and right-column detail panel. Servers and Connections are
included even though their editing functionality shipped in F1: F2 redesigns
their overview/detail presentation while preserving their existing behavior.

The four out-of-scope catalogs (Activities, Balance, Factions and
Augmentations) are not added to F2. F2 reuses the F1 working copy, validation,
Problems, JSON preview, publishing, reference-resolution and dirty-tracking
infrastructure. No parallel content schema or duplicate editing lifecycle
is introduced.

##### F2.1 — shared type-specific catalog and detail architecture

- [ ] Establish the common contracts/templates for registering a dedicated
  overview list and detail panel per content type without forcing generic
  columns or generic forms.
- [ ] Make search, sorting, type-specific filtering, keyboard navigation,
  row validation/draft indicators and selection behavior standard across
  all ten catalogs.
- [ ] Keep list selection, detail selection, JSON preview, Problems
  navigation and working-copy edits synchronized.
- [ ] Add reusable presentation primitives for grouped/collapsible detail
  sections, typed field controls and contextual relationship navigation.
- [ ] Add tests for shared list behavior, selection synchronization and
  type-specific view resolution.

**Acceptance:** every in-scope catalog resolves to its own overview and
detail experience; common list interactions behave consistently; no
catalog silently falls back to the old generic presentation; shared F1
editing and validation state remains synchronized.

##### F2.2 — redesign Servers and Connections

- [ ] Implement dedicated server and connection overview lists with
  type-appropriate columns and filters.
- [ ] Redesign the Server detail panel into meaningful sections while
  retaining all F1 fields, validation, port selection, clone behavior and
  working-copy updates.
- [ ] Redesign the Connection detail panel with clear endpoint selection
  and relationship context while retaining typed endpoint pickers,
  validation, clone behavior and working-copy updates.
- [ ] Show contextual server/connection relationships and navigation.
- [ ] Add presentation tests covering field preservation, list behavior,
  edits, validation and cross-reference navigation.

**Acceptance:** all F1 server/connection operations remain available and
behave as before; the new overview lists and detail panels are type-specific
and present the same underlying definitions without schema changes.

##### F2.3 — Capabilities and Programs

- [ ] Implement dedicated overview lists, type-specific columns, search,
  sorting and relevant filters.
- [ ] Implement complete detail editing for all typed fields and
  capability/program relationships.
- [ ] Show contextual inbound/outbound references and navigate to related
  milestones, systems, programs and conditions as applicable.
- [ ] Add view-model, editing round-trip, validation and reference tests.

**Acceptance:** Capabilities and Programs can be created, cloned, edited,
validated and inspected without raw JSON editing; their lists and detail
panels expose the relevant relationships.

##### F2.4 — Systems and Milestones

- [ ] Implement dedicated overview lists and complete detail panels.
- [ ] Implement the recursive AllOf/AnyOf/Not condition builder for every
  legal condition leaf, including nested editing, validation feedback and
  definition round-tripping.
- [ ] Edit milestone grants, triggers and related progression references
  through typed controls.
- [ ] Show contextual references to capabilities, programs, systems,
  milestones and narrative dependencies where applicable.
- [ ] Add focused tests for nested condition trees, invalid references,
  edits and serialization/definition round-tripping.

**Acceptance:** Systems and Milestones support complete editing; condition
trees round-trip without loss; invalid or dangling references surface in
the shared validation/Problems model.

##### F2.5 — Events and Discoveries

- [ ] Implement dedicated overview lists and complete detail panels.
- [ ] Implement fact selection from the code-owned vocabulary and
  payload-aware filter rows, constraining fields/operators/values to the
  selected fact's declared payload.
- [ ] Implement event outcomes, discovery relationships and narrative
  prerequisites using typed reference controls.
- [ ] Show contextual links among facts, events, discoveries and other
  narrative targets.
- [ ] Add tests for fact/filter editing, payload compatibility, references,
  validation and round-tripping.

**Acceptance:** Events and Discoveries can be fully authored through the
UI; fact/filter controls use the authoritative vocabulary; invalid payload
filters and references are reported through shared validation.

##### F2.6 — Dialogue entries and Images

- [ ] Implement dedicated overview lists and complete detail panels.
- [ ] Support dialogue entry text, choices, conditions, metadata and
  applicable narrative references through structured controls.
- [ ] Support image asset/path and all typed presentation/metadata fields,
  plus contextual usage references.
- [ ] Keep full dialogue-tree canvas editing out of scope; the catalog and
  detail panel must nevertheless edit the complete in-scope dialogue
  entry definitions.
- [ ] Add tests for text/choice/metadata editing, image metadata and
  reference navigation.

**Acceptance:** Dialogue entries and Images are completely editable in
their catalog/detail surfaces; no required typed field is deferred; the
separate dialogue-tree canvas remains out of scope.

##### F2.7 — contextual cross-references and overview/coverage integration

- [ ] Complete the reverse-reference index for all ten in-scope types.
- [ ] Show applicable inbound and outbound relationships in context, with
  navigation to the related item and field where possible.
- [ ] Ensure relationship views use the active working copy and update
  after draft edits, renames and reference changes.
- [ ] Integrate all ten catalogs with the content Overview and §11
  coverage checks; distinguish coverage findings from canonical validator
  errors as specified by the shared problem model.
- [ ] Add tests for reference-index correctness, rename impact, navigation
  and coverage projections.

**Acceptance:** applicable relationships are discoverable from either end;
draft changes are reflected without reload; Overview and coverage results
include all ten catalogs and navigate to their source items.

##### F2.8 — integration, documentation and phase close

- [ ] Verify all ten catalogs against the shipped content package and
  representative invalid/draft content.
- [ ] Verify the full load-edit-validate-preview-publish lifecycle for
  progression and narrative files, and regression-test the network
  lifecycle delivered by F1.
- [ ] Complete keyboard, focus, resizing and Dark/Light theme checks for
  every catalog and detail panel.
- [ ] Review automated test coverage, architecture boundaries and
  documentation; update this specification and related documentation to
  match delivered behavior.
- [ ] Run repository restore, build, tests and format checks.

**F2 exit criteria:** all ten content types have dedicated, complete
overview/detail experiences; standard list interactions work consistently;
all applicable relationships are navigable; F1 network behavior is
preserved; shared validation, Problems, preview and publishing work across
the full v1 content slice; coverage checks include all ten types; and
repository CI plus user runtime verification pass.

#### F3 — wizards

Implement the server and event wizards (§8), preview, draft autosave/undo
and impact strip.

#### F4 — editable graph

Implement Nodify editing (§7), including layers, wire confirmation,
drop-and-create, focus/backlinks and layout sidecar. Complete the time-boxed
editable drag/wire and layout-stability spike before full graph
implementation.

#### F5 — polish

Complete Light-theme verification, keyboard audit, read-only overview
entries for out-of-slice files, and documentation updates
(`DECISIONS.md`, `CODEBASE.md`, `ARCHITECTURE.md`).

Each implementation phase ends with restore/build/test/format from the
repository root (`DEVELOPMENT.md`). Work proceeds on feature branches;
commits and PRs follow the agreed review workflow. No merge to `master`
without explicit approval.

### F1 acceptance criteria

F1 is complete only when all of the following are demonstrated:

1. **Architecture:** App is the composition root; ShellWindow is a shell
   view; feature views and view models are separated; application workflows
   are not implemented in code-behind; dependencies are injected and
   view-model behavior is covered by tests.
2. **Source resolution:** launching against the repository resolves the
   source `Content/` directory (never a `bin/` copy), and the chosen root
   persists across launches.
3. **Loading:** shipped network definitions load correctly; per-file parse
   failures are reported without terminating the application.
4. **Working copy:** editing a server or connection marks the correct item
   and file dirty, and discarding restores the loaded state without disk
   changes.
5. **Network editing:** server and connection catalogs support real data,
   search/facets/sorting, detail editing, valid reference pickers and Clone
   as new.
6. **Validation:** invalid network content is represented consistently in
   field errors, catalog badges and Problems; selecting a problem navigates
   to its source.
7. **Publishing:** only dirty files are written; a file with errors is
   blocked while other valid dirty files can publish; warnings require
   acknowledgement; writes are atomic.
8. **Round-trip:** no-op publish reloads to semantically equal definitions,
   and a second unchanged publish produces identical bytes.
9. **Workspace integration:** header/root status, JSON preview and Output
   drawer show real session state; remaining out-of-scope surfaces are
   explicitly presentation-only.
10. **Quality:** architecture tests, restore/build/test/format and all
    applicable automated tests pass; documentation reflects the delivered
    behavior.

Out-of-slice files (`activities`, `balance`, `factions`, `augmentations`)
join after v1 by the same pattern (store load/publish per file, catalog +
detail, graph nodes where they reference v1 items).

## 13. Testing and acceptance

Tests follow repo conventions (`MethodName_StateUnderTest_ExpectedBehavior`,
project-local `Infrastructure/`, deterministic fakes; no wall-clock sleeps):

- **Infrastructure (store):** load → publish with no edits = semantically
  equal definitions, and a second publish = identical bytes (amended §10);
  edit one server → publish writes only `network.json`, atomically;
  invalid draft blocks its file's publish but not a clean file's; source
  resolution refuses `bin/` output roots; the chosen content root persists
  in app-data; manifest identity mismatch is reported, not fatal to listing.
- **Validators/coverage:** each §11 check has a focused test over a small
  in-memory working copy; self-gating milestone and unreachable-server
  cases included.
- **Package switching (Infrastructure/presentation):** selecting a
  manifest resolves its containing package; a successful load replaces the
  active session and persists the new root; a failed load leaves the prior
  session/root active; a dirty session offers Discard Changes and Open or
  Cancel, with Cancel preserving the working copy and discard clearing it
  only after the replacement package has loaded successfully.
- **Presentation (exe VMs):** shell navigation and surface selection
  commands; view-model state/commands; no view-model dependency on WPF
  controls; dirty tracking per file/item; condition builder round-trips
  AllOf/AnyOf/Not trees to definitions; reference pickers exclude
  nonexistent ids; wizard staging produces the expected definition diffs;
  graph edge creation/deletion maps to the correct underlying references;
  layout sidecar preserves positions across reload.
- **Architecture:** §5.2 rules; existing rules untouched. Verify the
  composition root, shell/view separation and feature-folder boundaries
  established in §5.3.

**Acceptance (author-visible):**

1. Launching the exe against the repo finds `Content/` (§9), loads the v1
   slice, and shows zero problems for the shipped content (or only the
   acknowledged §11 warnings).
2. Adding a server via wizard, wiring it to `harbor`, and publishing
   produces a minimal `network.json` diff that the game loads unchanged;
   the same content built via graph wiring produces the same diff.
3. Adding a narrative event via wizard with a mistyped `{placeholder}`
   cannot publish until fixed; fixing it clears the error everywhere
   (field, badge, Problems).
4. A milestone whose condition requires the capability it grants shows an
   error in catalog, graph and Problems simultaneously.
5. Renaming a capability id surfaces every referencing condition/milestone
   in referenced-by before publish, and publish is blocked while any
   reference dangles.
6. Dark and Light themes both render legibly with live switching.

## 14. Open questions — resolved 2026-12-16 (defaults accepted)

1. **Layout sidecar home (§7.3):** per-author app-data
   (`%LocalAppData%/NullByte/ContentEditor/graph-layout/<contentId>.json`).
2. **Theme sharing:** resolved 2026-12-17 — extract the existing game
   themes and common WPF styles into `NullByte.Wpf.Resources`, consumed by
   both `NullByte.Presentation` and `NullByte.ContentEditor`. The library
   contains only shared visual resources; each application retains its own
   composition root, application-specific resources and views.
3. **Event preview fidelity (§8.2):** labelled-approximate exe-local
   preview for v1.
4. **Dialogue depth (§3 D4):** complete catalog/detail editing of the
   dialogue entry definitions, including text, choices, conditions and
   metadata; the separate dialogue-tree canvas surface is out of scope.
5. **Exe distribution in-repo:** yes — built by `dotnet build NullByte.slnx`
   (dev-only), launched via `dotnet run --project NullByte.ContentEditor`.
