# Content Editor View Archetypes: Graph, List and Form, Table

**Status:** Implemented (P1–P5)  
**Owning projects:** `NullByte.Presentation` (`ContentEditor` editing model and `Shared/Controls` views)  
**Related:** `Specs/CONTENT_EDITOR.md`, `Docs/WPF.md` § Content Editor Hosting, `Docs/ARCHITECTURE.md`, `Docs/DEVELOPMENT.md`

This specification supersedes the read-only initial-scope restriction in `Specs/CONTENT_EDITOR.md` § 2.5 for the three type-local graph views (Servers, Dialogues, Augmentations). The cross-content unlock graph remains relationship-read-only (its edges never mutate content); a follow-up adds session-only node dragging, visible-node auto-layout and per-kind node filters, plus collapsible definition/inspector and diagnostics panels.

## 1. Context and problem

The content editor currently presents every registered content type through the same generic workspace: a content-type navigation list, an overview list with a schema-backed definition form, JSON mode, a dedicated structured event-rule editor, and one cross-content read-only unlock graph. Every type therefore looks like a collection of independent records even when its data is fundamentally relational or numeric:

- **Servers:** 50 server definitions live in `servers.json`, while the 68 directed connections between them live in `network-connections.json` (one source and 49 targets, 1-to-1 with server IDs). Editing topology currently means editing two JSON documents by ID.
- **Dialogues:** `narrative-dialogues.json` contains separate dialogue entries. Each entry has its own root and node/reply tree (`nodes`, `replies[].nextNodeId`, terminal replies without `nextNodeId`), plus conditional additions. Entries also reference one another through `requirements` and `additions[].condition` (`dialogueEntryCompleted`, `dialogueChoiceRecorded` with a `replyId`), and event rules can trigger dialogue scenes. A flat definition form hides all of that structure.
- **Augmentations:** 25 augmentations form a prerequisite relation through `prerequisites`; a flat form shows one definition at a time.
- **Balance:** `balance.json` is a flat map of 78 numeric settings with explanatory `//` comments (section headings plus per-key descriptions). The generic single-record form renders it as one long field list, not as an editable settings table.

The lossless `ContentJson*` document layer, schema-backed validation, diagnostics, dirty tracking and atomic publish already provide the foundation. The change is to let each content type select a fitting view archetype and to make the graph and table archetypes first-class editing surfaces over the same documents.

## 2. Goals and non-goals

### Goals

- Assign each registered content type one view archetype: **graph**, **list and form**, or **table**.
- Make Servers, Dialogues and Augmentations editable on graph canvases with direct node/edge editing and side-inspector field editing.
- Make Balance an editable grouped settings table with inline numeric value editing and read-only comments.
- Keep all structured views, JSON mode, validation, diagnostics, dirty tracking and publishing over the same in-memory lossless documents.
- Keep graph models, edit operations, cascade cleanup and layout WPF/Nodify-free and unit-testable.
- Keep cascade deletions safe through a confirmation step listing everything that will be removed.

### Non-goals

- Changes to Core gameplay, content DTOs, `ContentJsonSchemaCatalog`, manifest format version or checked-in content format.
- Persisting graph layout, camera or selection into content files or sidecar files.
- Undo/redo; destructive graph operations rely on the confirmation step and the existing dirty-then-publish workflow.
- Changing unlock graph edges/relationships or the specialized event-rule editor; node movement, kind filters and visible-node layout are presentation-only follow-up additions. List-and-form behavior for non-graph/non-table content stays otherwise unchanged.
- Graph views for Event rules, Narrative entries, Discoveries, Factions, Companies, Facilities, Courses, Crimes, Hardware, Programs or Unlocks.
- Non-dialogue nodes on the dialogue entry graph (milestones, discoveries, event rules) or faction nodes on the augmentation graph.
- A separate registered list content type for `network-connections.json` or `network-files.json`.
- Retargeting an existing dialogue reply edge by dragging its endpoint; reply retargeting stays an inspector/JSON edit in this scope.
- Launching or visually inspecting the WPF application during implementation verification.

## 3. Approved decisions

| # | Decision | Consequences |
|---|---|---|
| D1 | Each content type declares a **view archetype**: Graph, ListForm or Table. | Servers, Dialogues and Augmentations are Graph; Balance is Table; all other registered types are ListForm, preserving the current workspace and the Event rule specialized editor. JSON mode remains available for every type. |
| D2 | The three graph canvases support **direct canvas editing**: create/delete nodes, connect/disconnect edges and move nodes, with node fields edited in an inspector that reuses the definition form. | Graph operations mutate the shared backing documents through explicit WPF-free editor operations; they are not read-only projections. |
| D3 | Node positions are **session-only**. | Each graph runs deterministic auto-layout on first creation; manual drags and drop positions survive edits in the loaded editor session and are discarded when the editor session is recreated. Content JSON and schema do not change. |
| D4 | Dialogues have **two linked graph levels**: an entry-level reference graph and a per-entry conversation tree. Enter a dialogue node (or "Open conversation") to drill into its tree and return via a breadcrumb/Back action. | Entry-level edges are conditions referencing dialogue entries; tree-level edges are reply transitions. Both levels are editable. |
| D5 | Dialogue **entry-level edges** are entry-to-entry condition references from `requirements` and `additions[].condition`. Drawing `A -> B` writes `dialogueEntryCompleted(A)` into B's requirements (wrapping/appending in `allOf`); deleting an edge removes the condition that produced it. Milestone/discovery/other conditions and event-rule triggers are not graph edges. | External triggers and non-dialogue conditions remain visible/editable in the inspector. Choice-recorded edges are labelled with the referenced reply ID. |
| D6 | In the dialogue **tree level**, dragging from a node's reply handle to an existing node creates a new reply with a unique ID, placeholder text and `nextNodeId` pointing to that node; dropping on empty canvas creates a new node at the drop point plus the linking reply. Terminal replies are attached leaf chips, not nodes. Selecting a reply edits its ID/text in the inspector; Delete removes the reply. Root is changed through a "Set as root" action. | Reply deletion removes the reply object (not only clearing `nextNodeId`). Node creation through a reply link remains connected to the tree. |
| D7 | The Balance view is a grouped table: **Setting** (key, read-only), **Value** (inline numeric edit), **Description** (comment text, read-only in the table). Group headings are derived from leading comments. Search filters keys and descriptions. Comments are editable only in JSON mode. | No curation table or hardcoded category list; grouping works from the comment convention in `balance.json`. Table edits preserve comments, property order and scalar formatting where unchanged. |
| D8 | Deleting a node or disconnecting an edge **cascades cleanup of all validated references** to it across the content pack. A confirmation dialog lists what will be removed whenever the operation removes more than the node/edge itself; no prompt is shown when nothing else is affected. Cancelling makes no mutation. | The editor owns reference cleanup for the relation sites listed in § 4.7. If no confirmation service is available, a confirmation-required operation is cancelled. |
| D9 | Graph and table archetypes replace list-and-form as the only structured view for their types; JSON mode and the existing validation/publish flow stay unchanged. | Existing list-and-form behavior for all ListForm types (including the event-rule editor) is unchanged. Graph/table views are the primary editing surface for their types. |

## 4. User-visible behavior

### 4.1 View selection and navigation

- The content-type navigation list remains the left pane: selecting a type shows its archetype's structured view in the main area, and the bottom diagnostics panel and header controls (mode switch, validation indicators, Publish, Close) remain.
- The existing **Structured / JSON** switch stays. For a Graph or Table type, Structured shows that type's graph or table; JSON shows the file JSON editor as today. Invalid JSON still blocks returning to Structured and keeps the per-document draft. Switching content types preserves each document's draft and unsaved edits.
- Existing ListForm content types (Narrative entries, Discoveries, Unlocks, Journal guide entries, Facilities, Courses, Companies, Crimes, Factions, Hardware, Programs, Event rules) behave exactly as before: overview list, search, New/Duplicate/Delete, definition field editor and diagnostics navigation.
- The existing cross-content unlock graph under Relationships remains reachable and read-only as before.

### 4.2 Shared graph canvas behavior

All three graph views follow these rules:

- **Layout regions:** content-type navigation on the left, the graph canvas in the centre, and the selection inspector on the right. The inspector reuses `ContentDefinitionEditorViewModel`/field editing for the selected node definition (including highlighted properties from diagnostics). Dialogue's two levels are both rendered in the centre region with level navigation.
- **Projection source:** graphs are projected only from the in-memory editor documents, never from a running game session or runtime queries.
- **Selection:** selecting a node shows its definition in the inspector and highlights the canvas node; selecting an edge/reply shows its relationship details (and, where the edge owns content such as a reply, its editable fields). Clicking empty canvas clears selection.
- **Field edits:** inspector edits mutate the backing JSON node through the existing field editor and run the same refresh pipeline as list-and-form: revalidate the pack, refresh navigation counts/overview, refresh dependent graph projections, update diagnostics/dirty state, and reload a clean JSON draft. Invalid field input stays in the editor field with its error and does not mutate the document.
- **Canvas mutations:** create node/definition, duplicate where the content type already supports Duplicate, delete node, draw edge, remove edge and drag node. Canvas commands are unavailable (disabled) when not applicable (for example, a non-collection or a missing selection). Commands never mutate a document directly from the view; the WPF-free view model performs the mutation.
- **Duplicate** keeps existing list-and-form semantics: clone the definition object, assign a new unique identity, insert next to the source, and do not copy incident edges. Validation diagnostics report follow-up conflicts (for example duplicate hostname) until the user edits the clone.
- **Node identity and labels:** each node uses its definition's identity property as its stable graph ID where present (falling back to a deterministic path/index key for malformed nodes). Labels prefer the authored display field (`hostname` for servers, `title` for dialogue entries, node ID/text for dialogue nodes, `name`/ID for augmentations) with a readable fallback.
- **Invalid references:** malformed content (for example created in JSON mode) must not crash or silently disappear. Edges with a missing endpoint are shown as invalid/diagnostic edges, with a missing-reference placeholder node (or an explicit invalid edge marker when placeholders are not meaningful); diagnostic styling and shared validation diagnostics identify the problem.
- **Diagnostics integration:** shared `ContentDiagnostic` entries are matched to graph nodes/edges by source file, definition ID and JSON path. Selecting a diagnostic navigates to the owning content type, selects the matching node/edge, highlights the affected property in the inspector, and focuses the node when possible. Graph-specific validation uses the same diagnostic model; no separate error channel is added.
- **Camera and navigation:** pan, mouse-wheel zoom at cursor, fit, centre-on-selection, minimap and keyboard shortcuts (`+`, `-`, `F`, `Escape`) follow the existing unlock-graph and Network Map interaction pattern. Search locates matching nodes by label/ID and selects or centres the first match; no-match state is visible.
- **Session layout:** the first projection of a graph in an editor session assigns each node its deterministic auto-layout position. Dragging a node updates only the session position map. Refreshes after edits preserve positions for surviving node keys; newly created nodes receive a deterministic position, except dialogue nodes created by dropping a reply on empty canvas, which use the drop point. Deleted nodes lose their positions. Closing and reopening the overlay within the same loaded editor session keeps positions; recreating the editor host/workspace resets them. No layout position is serialized.
- **Cascade confirmation:** before applying a destructive operation, the editor computes a cleanup plan listing the primary object(s) and every additional definition/edge/reference that will be removed, grouped and counted with readable descriptions. If the plan removes only the selected node/edge itself, the operation applies immediately. Otherwise a confirmation dialog shows the plan and asks to confirm or cancel. Cancelling leaves the documents unchanged. The WPF-free workspace receives the confirmation service; the host passes the shared `IDialogService`, and a missing/null service cancels confirmation-required operations.

### 4.3 Servers graph

- **Nodes:** one node per object in `/servers` of the `network.servers` document (`servers.json`). Node labels show `hostname` (falling back to `id`); the node identified by `network.json`'s `homeServerId` is visibly marked as home. Useful summary detail (for example RAM, required hacking level, ports/root flags) may be shown on the card.
- **Edges:** one directed edge per object in `/connections` of the `network.connections` document (`network-connections.json`) from `from` to `to`. The edge is shown with authored direction; runtime symmetrisation is not implied.
- **Create server:** New adds a server object to `/servers` using the existing schema-default definition creation and a unique generated ID. The new node is selected and its inspector opens; validation guides required fields.
- **Connect:** dragging from a node's output connector to another server adds `{ "from": <sourceId>, "to": <targetId> }` to `/connections`. Self-connections and exact duplicate connections are rejected at interaction time (no mutation, visible status). Other invalid cases remain validation diagnostics.
- **Disconnect:** deleting an edge removes its connection object from `/connections`.
- **Delete server:** computes cascade cleanup: remove the server from `/servers`, incident connections from `/connections`, `network.files` entries whose `serverId` equals the deleted server ID, `narrative.discoveries` entries whose `hostname` equals the deleted server's hostname (case-insensitive), and hostname entries matching that hostname in `backdooredServers` arrays under validated faction requirements. The current home server cannot be deleted (delete action disabled/explained, because `homeServerId` must remain valid and there is no implicit replacement). Confirmation lists every additional item removed.
- **Inspector:** selects the server JSON object and reuses the generic definition form; `ports` and other arrays/objects keep their existing validated JSON text editing. Network files and discoveries remain separate content types/behaviours and are not shown as server graph nodes.

### 4.4 Dialogues graph

#### Entry level (default level for `narrative.dialogues`)

- **Nodes:** one node per entry in `/dialogues` (`narrative-dialogues.json`), labelled by `title`/`id` with kind/act/category detail where useful. The inspector uses the generic definition form for the entry's metadata (`id`, `kind`, `act`, `category`, `title`, `rootNodeId`, `requirements`, `pendingNotice`).
- **Edges:** every leaf condition in the entry's `requirements` or in any `additions[].condition` that references another dialogue entry (`dialogueEntryCompleted` or `dialogueChoiceRecorded`) produces a directed edge from the **referenced entry** to the **referencing entry**. The edge label distinguishes the relationship (entry completed, or choice recorded with the referenced reply ID). Multiple references between the same pair appear as separate edges keyed by their condition path. Composites (`allOf`, `anyOf`, `not`) are traversed; only leaves referencing dialogue entries become edges.
- **Draw edge `A -> B`:** if B has no `requirements`, set it to `{ "type": "dialogueEntryCompleted", "entryId": A }`. If B's requirement is an `allOf`, append the condition to its `conditions` array; otherwise wrap the existing requirement and the new condition in an `allOf` with the existing condition first. Reject self-edges and drawing a duplicate requirement edge for the same referenced entry (no mutation). The new condition is inserted with the rest of the requirements preserved.
- **Remove a requirement edge:** removes that specific leaf condition. Prune empty composites upward; if pruning leaves no requirement, remove the `requirements` property. If the edge came from an addition condition instead, the owning addition is removed (its `condition` is required), with confirmation listing the addition because more than the condition is removed.
- **Create entry:** New adds a dialogue entry with generated unique `id`, schema defaults and one initial root node (generated unique node ID, non-empty placeholder text, empty `replies`/`additions`) with `rootNodeId` pointing to it, so the new entry is structurally usable on the canvas. The entry node is selected.
- **Duplicate entry:** clones the entry as today with a new unique entry `id`; internal node/reply IDs are preserved within the cloned entry. No external edges are copied; diagnostics report any content conflicts.
- **Delete entry:** removes the entry from `/dialogues` and cascade-cleans validated references to the entry and its replies: dialogue requirement/addition conditions and event-rule requirement conditions referencing the entry or its replies are removed (pruning composites); `queueDialogueScene` effects naming the entry are removed from rules. Confirmation lists all additional removals.
- **Drill down:** double-clicking an entry or choosing "Open conversation" opens the tree level for that entry, with a breadcrumb/Back control returning to the entry-level graph. Selection and camera state for the entry graph are preserved while drilling in and back within the session.

#### Tree level (one dialogue entry)

- **Nodes:** one node per object in the entry's `nodes` array, identified by `id`, labelled with node text (and/or ID). The node whose ID equals `rootNodeId` is visibly marked as root (and supports "Set as root").
- **Edges:** a reply with `nextNodeId` produces a directed edge from its owning node to the target node, labelled with the reply text/ID; a reply without `nextNodeId` is drawn as an attached terminal leaf chip on its owning node, not as a separate canvas node. Selecting a reply edge or chip selects the reply; the inspector exposes its editable `id` and `text` (and shows its target/terminal state). Editing text updates the edge/chip label. Additions are indicated on the node and edited through the inspector/JSON.
- **Create reply to existing node:** dragging from a node's reply handle and dropping on an existing node inserts a reply object into the source node's `replies` array with a unique-in-entry generated ID, non-empty placeholder text and `nextNodeId` set to the target node ID. The new reply is selected.
- **Create node with reply:** dropping the same drag on empty canvas inserts a new node into the entry's `nodes` array at the session drop position with a unique-in-entry generated ID, non-empty placeholder text and empty `replies`/`additions`, and inserts the linking reply in the source node pointing to it. The new node (or reply) is selected and the inspector opens for editing.
- **Delete reply:** removes the reply object from its owning node's `replies` array (including terminal replies). Any conditions referencing that entry + reply ID via `dialogueChoiceRecorded` are cascade-cleaned; confirmation lists affected references, otherwise the reply deletes immediately.
- **Delete node:** removes the node from `nodes` and removes every reply on other nodes whose `nextNodeId` references it, plus any conditions/additions/effects referencing replies that were removed. Deleting the entry's root node is blocked while other nodes remain (the user sets another root first); deleting the only node of an entry removes the whole dialogue entry through the entry-deletion cascade, with confirmation. Deleting any other node with incoming replies or external references shows the confirmation plan; unreferenced leaf nodes delete immediately.
- **Set as root:** sets `rootNodeId` to the selected node's ID; the root marker moves.

#### Reference cleanup shared by both levels

- Removing a condition leaf inside a composite removes the leaf and prunes composites that become empty (`allOf`/`anyOf` with no conditions, `not` with no condition), clearing the owning `requirements` property if nothing remains.
- Removing an addition because its condition referenced a deleted entry/reply removes the whole addition from its node's `additions` array.
- A reply removed as a cascade consequence of deleting a node or entry triggers the same `dialogueChoiceRecorded` reference cleanup as directly deleting that reply.
- Conditions referencing non-dialogue content (milestones, discoveries, unlocks, programs, capabilities) are never created, removed or rewritten by dialogue graph operations.

### 4.5 Augmentations graph

- **Nodes:** one node per object in `/augmentations` of `augmentations.json`, labelled by `name`/`id`; the inspector uses the generic definition form for all augmentation fields (`name`, `description`, `basePrice`, `baseReputation`, `sellerFactionIds`, `prerequisites`, `effects`, `repeatable`, `id`).
- **Edges:** a prerequisite ID in an augmentation's `prerequisites` array produces a directed edge from the prerequisite augmentation to the dependent augmentation. Seller factions, effects and hardware prerequisites are not graph nodes or edges.
- **Draw edge `A -> B`:** appends A's ID to B's `prerequisites` array (preserving existing entries and order). Self-edges and duplicate prerequisite IDs are rejected at interaction time (no mutation).
- **Remove edge:** removes that ID from the dependent augmentation's `prerequisites` array; the array property is preserved even when it becomes empty.
- **Create / Duplicate / Delete:** New creates an augmentation with schema defaults and unique ID; Duplicate clones the definition with a new unique ID without copying incident prerequisite edges; Delete removes the augmentation from `/augmentations` and removes its ID from every other augmentation's `prerequisites` array. Confirmation lists dependents whose prerequisite entries will be removed; deletion with no dependents applies immediately.
- Hardware definitions and their own `prerequisites` are not part of this graph and are not modified by augmentation deletion.

### 4.6 Balance table

- **Rows and order:** one row per top-level property of the Balance document root (`balance.json`), in file order. Columns: **Setting** (the key, read-only), **Value** (the current scalar), **Description** (comment text, read-only). The table replaces the overview/definition panes for Balance; the content-type navigation, JSON mode, diagnostics and header actions remain.
- **Grouping from comments:** the lossless document supplies each property's leading comments in order. The last leading comment of a property is its **Description**; when a property has two or more leading comments, the preceding comment(s) establish a new group heading, starting a group displayed above that row (the current checked-in file follows "section heading comment + description comment" for the first key of each section, and one description comment for subsequent keys; 12 headings and 66 descriptions across 78 keys). Rows with no leading comments belong to the current group; if no group exists yet they appear under an unlabelled/default leading group. Group order is the order of first appearance.
- **Comment formatting:** leading `//` comment text is displayed without the `//` marker and trimmed for display; block comments are displayed as text. Group headings and descriptions are display-only; the table never edits or rewrites comments, and value edits preserve all comments and property order in the backing document.
- **Value editing:** Value cells parse input with the same numeric validation used by definition number fields. Valid numeric input replaces that property's scalar node in the shared document (comments/property order preserved) and runs the normal validation/diagnostics/dirty/draft refresh. Invalid input stays in the cell with a visible field error and leaves the backing document unchanged. Non-numeric or nested values (only possible through JSON mode or malformed content) render as read-only JSON text with the shared schema validation diagnostic; they are not silently coerced.
- **Search/filter:** a search box filters rows case-insensitively by key or description text; groups with no matching rows are hidden and a no-match state is visible. Editing remains available for visible matching rows.
- **No application state in content:** group labels, search text and row selection are editor UI state only.

### 4.7 Cascade cleanup reference coverage

Cascade cleanup operates on the same reference sites that Core content validation enforces. The editor maintains a WPF-free reference cleanup planner/executor covering:

| Deleted/mutated object | Cleanup sites |
|---|---|
| Server (by ID and hostname) | `/servers`; `network-connections.json` `/connections` `from`/`to`; `network-files.json` `/files` `serverId`; `narrative-discoveries.json` `/discoveries` `hostname`; `factions.json` `/factions/*/requirements/backdooredServers` hostnames; `network.json` `homeServerId` is a hard block, not a cascade target. Rule filter payload values are not content references and are not rewritten. |
| Connection edge | the matching `/connections` object only. |
| Augmentation (by ID) | `/augmentations`; `prerequisites` entries in other augmentations. |
| Augmentation prerequisite edge | the matching ID entry in the dependent augmentation's `prerequisites` array. |
| Dialogue entry (by ID) | `/dialogues`; requirement/additions condition leaves in all dialogue entries referencing the entry or its replies (`dialogueEntryCompleted`, `dialogueChoiceRecorded`); event-rule requirement condition leaves referencing the entry or its replies; event-rule `queueDialogueScene` effects naming the entry. |
| Dialogue node (by entry ID + node ID) | the node in `/nodes`; replies on any node of that entry whose `nextNodeId` equals the deleted node ID; conditions referencing replies removed by this operation are cleaned as for reply deletion. |
| Dialogue reply (by entry ID + reply ID) | the reply object in its owning node's `/replies`; `dialogueChoiceRecorded` condition leaves across dialogue entries and event rules matching that entry ID and reply ID; an addition whose condition becomes a removed leaf is removed as a whole. |
| Dialogue entry-level edge | the specific condition leaf at its JSON path, pruning empty composites (or the owning addition when the edge came from an addition condition). |

All cleanup executes over the shared `ContentJson*` documents, updates every affected document's dirty state, and is followed by the normal full-pack validation and diagnostics refresh. Deletion of the home server and of a dialogue entry's root node while other nodes remain are blocked rather than cascaded.

## 5. Architecture and ownership

### Projects and boundaries

- Only `NullByte.Presentation` changes. `NullByte.Core` remains independent of Presentation, I/O and the editor; no Core records, validation rules, catalogues or JSON DTOs change. `NullByte.ScriptApi` and `NullByte.Scripting` are untouched. No new package references are added; Nodify 7.3.0 and AvalonEdit remain the existing WPF dependencies.
- The existing boundary rule stands: types under the `NullByte.Presentation.ContentEditor` namespace remain WPF/Nodify-free, enforced by `ContentEditorBoundaryTests`. Graph projection models, layout, session layout state, edit/cascade operations, table rows/grouping and all view models live there. Nodify and WPF types stay confined to WPF views/code-behind in `NullByte.Presentation/Shared/Controls` (or a new controls subfolder) and view data templates.

### Content type registration and dispatch

- `ContentTypeRegistration` gains a view-archetype property with values **ListForm** (default), **Graph** and **Table**. Existing constructor calls and custom registrations remain valid by defaulting to ListForm. `ContentTypeCatalog` declares the mappings: `network.servers`, `narrative.dialogues`, `augmentations.augmentations` = Graph; `balance.balance` = Table; every other current registration = ListForm. `ContentSpecializedEditor.EventRule` continues to select the structured event-rule editor within ListForm.
- `ContentEditorWorkspaceViewModel` selects the main-area presenter from the selected type's archetype. ListForm keeps the existing overview/definition pipeline; Graph hosts the type's WPF-free graph editor view model; Table hosts the Balance table view model. JSON mode still replaces the main-area presenter and keeps per-document draft behavior.
- Graph-specific editing is selected by content type (server graph, dialogue two-level graph, augmentation graph) through WPF-free editor view models/projectors under `ContentEditor`, with no WPF/Nodify dependencies.

### Graph model and edit pipeline

- Each graph has a pure projection from `ContentPackWorkspace` documents to immutable node/edge records containing stable IDs, labels/details, kinds, owning content type/definition/JSON path, diagnostics and relationship metadata. Projections are WPF/Nodify-free and deterministic.
- A deterministic layout engine computes initial node positions from topology with stable tie-breakers (reusing or generalising the existing unlock-graph layout helpers where practical; do not duplicate the Network Map layout logic). Session position overrides are kept per graph view model keyed by node ID, with selection/camera state following the existing unlock-graph patterns.
- Mutations live in explicit WPF-free editor operations (per graph, plus shared condition/reference cleanup helpers) that mutate the shared `ContentJsonObject`/`ContentJsonArray` nodes, enforce preconditions (for example reject self/duplicate edges), and invoke the workspace refresh/validation/diagnostics pipeline. No view code mutates JSON.
- Destructive operations are split into **plan** and **apply**: compute a `CascadePlan` (what additional references would be removed, with counts/descriptions and JSON paths), obtain confirmation through an injected confirmation abstraction (`IDialogService` from the host, or a delegate/small interface for tests), then apply the planned mutations. A cancelled or unavailable confirmation performs no mutation. Applying a plan mutates all affected documents in one synchronous editor operation and triggers one validation/refresh pass.
- Condition-tree cleanup helpers operate on the shared JSON condition objects (`type`, `conditions`, `condition`, `entryId`, `replyId`), prune empty composites deterministically, and align with the condition shapes accepted by `ContentJsonSchemaCatalog` and Core validation.
- The Balance table view model derives rows/groups from the document root properties and their attached leading comments, exposes inline value editing via the same number validation rules as `ContentDefinitionFieldViewModel`, and raises the same workspace change callback.

### Interaction with existing editor infrastructure

- `ContentEditorHostViewModel` stays the lazy session owner and passes an optional `IDialogService` into the workspace for cascade confirmations (existing construction paths without dialogs still compile; confirmation-required operations cancel). The overlay view switches between list-and-form panels, graph/table views and the JSON editor based on the workspace mode and selected type's archetype. Overlay/code-behind keeps only focus, visibility and view-only event wiring; graph canvas drag/connect gestures translate into view-model commands/mini-operations with no direct JSON writes.
- Theme brushes use existing `DynamicResource` keys for both Enhanced and Classic, dark and light themes; Nodify colour keys follow the existing unlock-graph/Network Map mappings. No hardcoded dark-only palette is introduced.
- Existing diagnostics/status, dirty tracking, auto-discovery-file creation, publish confirmation and atomic publish stay as implemented.

## 6. Dependencies and migration

- No dependencies on new external packages or other specifications' phases.
- No content migration: checked-in JSON stays valid and structurally unchanged. Existing tests/registrations that construct `ContentTypeRegistration` without the new property must continue to compile and keep ListForm behavior.
- Existing list-and-form tests remain valid for ListForm registrations. Tests covering `ContentTypeCatalog` mapping may need updates for the new archetype values, and Balance tests that previously exercised the generic single-record form via `ContentEditorWorkspaceViewModel` should use the table view model/behaviour where they assert the Balance UI.

## 7. Implementation phases

Each phase lands with its own WPF-free tests and keeps the solution building/green. Documentation updates land in the final phase once all three archetypes are present (or per phase if behaviour is exposed earlier).

| Phase | Deliverable | Depends on |
|---|---|---|
| P1 | View-archetype metadata on `ContentTypeRegistration` and `ContentTypeCatalog`; workspace dispatch; **Balance table** view model and WPF table view with grouping, inline value editing, search and diagnostics selection; JSON mode continues to work. | — |
| P2 | Shared graph foundation: immutable projection/edit models, deterministic layout integration, session layout/selection/camera view model behavior, cascade plan/confirm service and condition/reference cleanup helpers; **Servers graph** (nodes, connections in two documents, connect/disconnect/delete cascades, home-server block, inspector) and WPF canvas view. | P1 metadata/dispatch |
| P3 | **Augmentations graph** on the shared foundation: prerequisite DAG nodes/edges, connect/disconnect, create/duplicate/delete with prerequisite cascade cleanup and confirmation, inspector. | P2 |
| P4 | **Dialogues two-level graph**: entry-level reference graph with condition edges/write-requirement/removal, drill-down tree level with reply drag-to-node/empty, terminal chips, reply selection/edit/delete, set root, delete cascades across dialogues and event rules, inspector and level navigation. | P2 |
| P5 | WPF view/polish pass and verification: theme/resource coverage, keyboard/search/minimap behavior at 1200x800, overlay focus behavior, updated living docs (`Docs/WPF.md`, `Docs/ARCHITECTURE.md`, `Docs/DEVELOPMENT.md`) and broader test run. | P1–P4 |

## 8. Acceptance criteria

### View selection and boundaries

- [ ] `ContentTypeRegistration` carries a view archetype defaulting to ListForm; existing registrations without it still build and behave as ListForm.
- [ ] `ContentTypeCatalog` maps Servers, Dialogues and Augmentations to Graph, Balance to Table, and all other current types to ListForm.
- [ ] Selecting a Graph/Table type displays its graph/table structured view; JSON mode still edits the same file and invalid JSON still blocks returning to Structured.
- [ ] Existing list-and-form views, event-rule editor, unlock graph, diagnostics, dirty tracking and Publish behavior are unchanged for ListForm types.
- [ ] Types in `NullByte.Presentation.ContentEditor` remain free of WPF/Nodify references (boundary test passes and covers new graph/table types).

### Shared graph behavior

- [ ] Graph projections are built from in-memory editor documents only and do not query a running game session.
- [ ] Node selection populates the inspector with the shared definition editor; inspector edits mutate the backing document, revalidate, update diagnostics/dirty state and refresh the graph while preserving selection/camera where possible.
- [ ] Selecting a diagnostic navigates to and selects the affected graph node/edge and highlights the affected inspector property; invalid/missing reference edges are represented diagnostically and do not crash projection.
- [ ] Node dragging updates only session positions; positions survive refreshes within the loaded editor session, are not written to content JSON, and reset when the editor session is recreated.
- [ ] Deterministic initial layout is stable for unchanged content and covered by pure layout tests.
- [ ] Creating/deleting nodes and connecting/disconnecting edges rejects invalid self/duplicate operations before mutation and preserves comments/property order/scalar formatting elsewhere in the documents.
- [ ] Deleting an object with dependents shows a confirmation plan listing the additional removals; cancelling (or missing confirmation service) leaves all documents unchanged; applying updates every affected document's dirty state and refreshes validation once.

### Servers

- [ ] Server nodes come from `/servers`; connection edges come from `/connections` with authored `from -> to` direction; the current home server is visibly marked.
- [ ] Creating a server adds a schema-default server with unique ID; connecting adds a connection object; disconnecting removes only that connection object.
- [ ] Deleting a server cascades incident connections, `network-files` entries by `serverId`, discoveries by hostname and faction `backdooredServers` hostname entries, with confirmation listing them; deleting the home server is blocked with an explanation.
- [ ] Deleting a server with no dependents removes only the server without a confirmation prompt.

### Dialogues

- [ ] Entry graph shows one node per `/dialogues` entry; edges represent `requirements` and `additions[].condition` leaves referencing other dialogue entries, labelled by relation/reply; non-dialogue conditions and event rules are not nodes/edges.
- [ ] Drawing `A -> B` writes `dialogueEntryCompleted(A)` into B's requirements (creating, appending to `allOf`, or wrapping in `allOf`) without disturbing existing requirements; self/duplicate requirement edges are rejected.
- [ ] Removing a requirement edge removes its condition leaf and prunes empty composites/clears empty requirements; removing an addition-derived edge removes the owning addition with confirmation.
- [ ] New dialogue entries start with one root node and valid `rootNodeId`; drilling into an entry shows its nodes and reply transitions, terminal replies as leaf chips, and Back returns to the entry graph.
- [ ] Dragging a reply handle onto an existing node creates a uniquely identified reply with next-node link and placeholder text; dropping on empty canvas creates a new uniquely identified node at the drop point plus the linking reply; selecting a reply allows editing id/text and deleting the reply removes the reply object.
- [ ] Set-as-root updates `rootNodeId` and the root marker.
- [ ] Deleting a dialogue entry, node or reply performs the specified reference cascade across dialogue documents and event-rule conditions/effects, with confirmation when more than the selected object is removed; deleting the root node is blocked while other nodes remain, and deleting the only node removes the entry.

### Augmentations

- [ ] Augmentation nodes come from `/augmentations`; edges come from prerequisite IDs pointing from prerequisite to dependent; seller factions/effects/hardware are not nodes/edges.
- [ ] Drawing an edge appends the prerequisite ID (rejecting self/duplicate); removing an edge removes only that ID and preserves the array property; duplicate/self/reverse-invalid constraints match validation diagnostics.
- [ ] Deleting an augmentation removes its ID from all other augmentations' `prerequisites` arrays with confirmation naming the dependents; no confirmation when no dependents exist.

### Balance table

- [ ] Table rows follow document property order with read-only Setting and Description columns and an editable numeric Value column.
- [ ] Group headings/descriptions are derived from leading comments using the specified last-comment-description/multi-comment-heading rule; checked-in `balance.json` renders 12 groups and 78 described rows without rewriting the file.
- [ ] Valid value edits mutate only the value scalar, preserve comments/order and trigger validation/dirty/draft refresh; invalid input shows a field error and does not mutate the document; non-numeric/nested values show read-only JSON with schema diagnostics.
- [ ] Search filters rows by key or description and shows a no-match state; group labels/search/selection are not written to content.
- [ ] Table edits are visible in JSON mode and JSON-mode valid edits refresh the table.

## 9. Verification and documentation

- **Automated tests:** add WPF-free tests under `NullByte.Presentation.Tests/ContentEditor/` covering view-archetype registration/defaults, workspace dispatch, each graph projection (including malformed/missing references), deterministic layout/session positions, graph mutation operations and document preservation, cascade plan/apply/cancel across multiple documents, condition-composite pruning, dialogue entry/tree operations, augmentation prerequisite operations, balance grouping/value validation/search, confirmation invocation, and diagnostics-to-selection navigation. Use temporary content copies (`TemporaryContent`) and fake confirmation services; avoid wall-clock dependence.
- **WPF/view tests:** extend existing content-editor view/binding/resource tests for archetype switching, graph canvas/inspector construction, table rows and theme `DynamicResource` keys; keep the boundary test enforcing no WPF/Nodify in `NullByte.Presentation.ContentEditor`. Do not launch the application for visual inspection.
- **Commands:** run from the repository root in PowerShell, targeted tests first then full checks:
  - `dotnet test NullByte.Presentation.Tests/NullByte.Presentation.Tests.csproj`
  - `dotnet test NullByte.slnx`
  - `dotnet format NullByte.slnx --verify-no-changes --severity warn`
- **Documentation ownership:** update `Docs/WPF.md` § Content Editor Hosting (view archetypes, graph editing/cascade behavior, balance table, session layout), `Docs/ARCHITECTURE.md` content-editor description (WPF-free graph/table view models, registration metadata, cascade planner), and the content-editor summary in `Docs/DEVELOPMENT.md`. Do not add history or stale speculative notes; `Specs/CONTENT_EDITOR.md` remains the earlier historical spec and is not rewritten beyond this spec's stated supersession.

## 10. Resolved decisions and residual risks

- **Root-node deletion (resolved):** deleting a dialogue entry's root node is blocked while other nodes remain; deleting the only node removes the entry with entry-deletion cascade.
- **Composite condition cleanup (resolved):** remove the referencing leaf, prune empty `allOf`/`anyOf`/`not` containers, and remove `requirements` when empty; non-empty single-child composites remain as authored.
- **Home server deletion (resolved):** blocked with an explanation because `homeServerId` has no automatic replacement.
- **Identity edits in the inspector:** changing a definition's identity field (`id`, server `hostname`) can make references in other documents stale under existing editor behavior; the graph re-projects and surfaces validation diagnostics rather than auto-rewriting IDs.
- **No undo/redo:** cascade cleanup is destructive to the in-memory draft until publish; confirmation and the existing unsaved-changes guard mitigate accidental loss.
- **Large-graph and tree usability:** 50 servers/68 connections and multi-branch dialogue trees remain testable with search, fit, minimap and inspector scrolling at the 1200x800 minimum window; automated view construction/binding tests cover the layout, and visual inspection remains the user's responsibility.
- **Node/reply placeholder names and ID generation:** implementations use collision-free generated IDs (`new`, `…-copy`, `reply`, `reply-N`, `<entry>.node`, `<entry>.node-N`) and non-empty placeholder text (`New reply`, `New node`, `New dialogue node`).
