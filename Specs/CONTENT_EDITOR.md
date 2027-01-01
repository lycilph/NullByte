# Content Editor

**Status:** Proposed  
**Owning projects:** `NullByte.Presentation`, `NullByte.Core`  
**Content location:** `Content/`  
**Scope:** A unified authoring editor for all manifest-backed JSON game content, including migration of all event-rule definitions from C# into JSON, with Nodify-based server-network and unlock-relationship graph views.

## 1. Context and goals

NullByte uses JSON content files to define much of the game's world, progression, narrative and gameplay configuration. Editing this content currently requires manually understanding the file formats and their relationships.

The goal is to provide a simple content editor that makes it possible to create, inspect and modify manifest-backed game content without requiring direct JSON editing for ordinary tasks.

The editor is an authoring tool, not a gameplay progression feature. It operates on an explicitly configured, writable content root and does not depend on a running game session.

The editor must support different kinds of content without forcing every type into an identical editing experience. Simple content should be easy to edit, while complex content should receive specialised interfaces.

All event-rule definitions currently embedded in C# must also become authored content. The runtime execution of rules and their effects remains in C#.

### 1.1 Goals

- Provide one editor for every manifest-backed content type.
- Make structured editing the normal workflow.
- Provide specialised editing experiences where they improve usability.
- Support direct JSON editing for advanced users.
- Preserve authored data losslessly across structured editing, JSON editing and saving.
- Make content relationships and references easy to navigate.
- Provide Nodify-based graph views for the server network and unlock progression relationships.
- Validate content while editing and before publishing.
- Move all event-rule definitions into JSON.
- Preserve existing gameplay behaviour during the event-rule migration.
- Keep the runtime independent of the editor.

### 1.2 Non-goals

- Allowing arbitrary C# execution from content.
- Moving gameplay calculations or effect implementations into JSON.
- Replacing the runtime content loader with editor-specific loading logic.
- Requiring every content type to have a completely unique editor.
- Making invalid content silently fall back to default definitions.
- Introducing a general-purpose scripting language for content authors.
- Hot-swapping published content into a running game session.
- Editing binary or media assets such as images, video or embedded presentation content.
- Making the runtime Enhanced Network Map depend on the editor or its content documents.
- Direct graphical editing of server connections or unlock relationships in the initial graph views.

## 2. Editor architecture

The editor uses a **hybrid architecture** combining common framework construction, specialised editors, an advanced JSON editor and read-only Nodify relationship graph views, all built on one shared, lossless content model.

### 2.1 Common editing framework

Every content type uses the same basic framework wherever applicable:

- Content navigation and selection.
- Overview lists for collection content types.
- Search, filtering and sorting.
- Create, duplicate and delete operations where the content kind supports them.
- Common metadata editing.
- Content reference selection and navigation.
- Validation and diagnostic display.
- Unsaved-change tracking.

The common framework provides a consistent experience and avoids implementing the same functionality repeatedly.

### 2.2 Type-specific editors

Some content types need more than a generic collection of fields.

They may provide specialised views for editing their structure and relationships.

Examples:

| Content type | Specialised editing experience |
| --- | --- |
| Servers and connections | Network graph and server configuration |
| Dialogue | Conversation and node editor |
| Event rules | Trigger, requirements and effects editor |
| Activities | Activity-specific configuration |
| Factions | Requirements, relationships and work configuration |
| Narrative | Entries, discoveries and unlock relationships |

A specialised editor must still use the common framework for navigation, validation, references and document state.

### 2.3 Advanced JSON editor

Every content definition must be accessible through an advanced JSON editing mode.

The JSON editor provides:

- Syntax highlighting.
- Formatting and indentation.
- JSON/schema validation.
- Autocomplete for known properties and values.
- Content ID suggestions.
- Reference validation.
- Diagnostics with line and column information.
- Undo and redo.
- Document search.

The structured editor remains the primary experience. JSON editing is intended for advanced changes, troubleshooting and content constructs that do not yet have specialised controls.

### 2.4 Shared content model

Structured editing, JSON editing, validation and saving must operate on the same underlying JSON document.

They must not maintain separate competing representations. Structured controls edit nodes within the backing document rather than serialising a separate DTO model.

The backing document must be lossless for authored content. Saving a definition must preserve:

- Comments, including `//` comments currently permitted by the content loader.
- Unknown but schema-valid properties that the structured editor does not expose.
- Property order and authored values.
- Exact scalar representations, including numbers and enum identifiers.

Formatting may be normalised deterministically when a file is serialised, so long as no semantic content is discarded and repeated saves produce stable output.

Switching between editing modes must preserve unsaved changes. Invalid JSON in advanced mode is kept as editor state until corrected and must not overwrite the backing document with unparseable data.

If a JSON definition cannot be represented by the structured editor, the editor must explain why and allow the user to continue in JSON mode. Switching to JSON mode and back must never silently discard valid authored data.

### 2.5 Relationship graph views

The editor provides Nodify-based graph views for visualising relationships across content:

- **Server network graph:** visualises server definitions and authored network connections from `network.json`.
- **Unlock graph:** visualises unlock sources, unlocks and content that requires them across the content pack.

Graph views are navigation and analysis surfaces over the same in-memory content documents used by structured and JSON modes. They are not separate content stores, do not read game runtime state or runtime queries, and are read-only in the initial scope.

Shared graph requirements:

- Nodify is used only in the WPF view and view code-behind layers. `NullByte.Presentation` already references Nodify 7.3.0 for the Enhanced Network Map; no second graph library or package version is introduced.
- Graph projections, node/edge records, layout and camera models are presentation-neutral and contain no WPF or Nodify types. They are unit-testable and subject to the same boundary checks as the Network Map view models.
- The existing read-only Nodify editor pattern and Nodify resource keys from the Enhanced Network Map are reused. Colours use `DynamicResource` theme brushes in both dark and light themes; no page-local palette or hardcoded dark-only colours are introduced.
- Node/edge layout is deterministic from content and stable across edits that do not change topology. Visual positions, selection and camera state are editor UI state and are not written into content JSON unless a future explicit layout feature requires it.
- Selecting a node or edge selects or opens its owning definition and, where applicable, its property in the structured editor. Diagnostics are reflected on graph elements and selecting a diagnostic can select the corresponding graph element.
- Graph updates from content edits are coalesced and preserve selection and camera state where possible.
- Graphs support search, pan, zoom at cursor, fit, centre and minimap, and remain usable at the 1200x800 minimum window.
- Dragging connectors or nodes to mutate definitions is not part of the initial scope. Any future graph editing must go through explicit document mutations with undo/redo and validation, never direct view mutation of the backing document.

#### Server network graph

- Built from the in-memory `network.json` content document, not from `GetNetworkOverviewQuery` or a running game session.
- One node per server definition, with the server referenced by `homeServerId` clearly identified. Nodes show useful authoring fields such as hostname, server ID, RAM, required hacking level, starting security/money, root-access flag and ports.
- One edge per authored connection, shown with its authored `from` -> `to` direction. The runtime symmetrises links in `NetworkState`; the editor indicates or validates that distinction rather than silently presenting the authored graph as undirected.
- Missing endpoints, self-links, duplicate or reverse-duplicate connections and other validation failures produce diagnostics and diagnostic graph placeholders rather than silently disappearing.
- Unreachable or isolated servers are placed in a visible tray/region. Layout uses deterministic BFS layers anchored on the home server with stable ordering; WPF-free layout helpers currently used by the Enhanced Network Map should be extracted or generalised rather than duplicated.
- Selecting a node navigates to its server definition; selecting an edge navigates to its connection entry.

#### Unlock graph

- A cross-content relationship view over the in-memory content pack, reached from a dedicated progression or relationships navigation entry. It is not registered as a content type.
- Nodes include unlocks, event rules and milestones, programs, hardware, journal guide entries, and narrative/dialogue conditions that reference unlocks.
- Edges include rule `grantUnlock` effects, program and hardware unlock effects, explicit `initiallyAvailable` markers, journal-guide `requiredUnlockIds`, condition `capabilityAvailable` references and rule requirements that reference unlocks or milestones. Edge labels distinguish grant, initial and requirement relationships.
- The primary layout flows left to right from grants/sources through unlocks to dependents/consumers using deterministic layered ordering and stable tie-breakers. Cycles, orphan unlocks and unreferenced sources are shown explicitly rather than hidden, and missing references appear as diagnostic nodes or edges with invalid state.
- Selecting a node or edge navigates to the owning definition and property. The graph re-projects from content edits with stable selection and layout where topology is unchanged.
- Gameplay gate overlays such as commands, UI surfaces or script capability checks are deferred until Core exposes an authoritative unlock-gate catalogue. Until then the editor must not duplicate `CapabilityGate` or Presentation unlock-visibility mappings in the unlock graph.

## 3. Content navigation and organisation

The editor provides a navigation area containing all registered content types.

Selecting a type opens its overview list or single-definition view. Selecting an item opens its details.

The standard layout is:

1. **Content navigation:** Select the content type or relationship view.
2. **Overview or graph:** Browse definitions or inspect relationships.
3. **Details:** Edit the selected definition.
4. **Advanced mode:** Open the selected definition or file in JSON.

Type-local relationship graphs, such as the server network graph, open from their owning content type. Cross-content relationship views, such as the unlock graph, are reached from a dedicated progression or relationships navigation entry and are not registered content types.

Each overview list should expose the fields most useful for identifying and comparing its entries.

Common list functionality includes:

- Search by name or ID.
- Sorting by relevant columns.
- Filtering where useful.
- Creating new entries.
- Duplicating existing entries.
- Deleting entries with confirmation.

The editor must discover available content files through the content manifest and registered content types. It must not depend on a hardcoded list of JSON filenames.

## 4. Content type registration

The editor supports extensibility through registered content types and editor providers.

A content type is one editable collection, section or single definition within a manifest-referenced content file. Several content types may share one file, and one file may contain singleton objects or nested structures that do not behave like lists.

A content type registration describes:

- Stable content type identifier.
- Display name and navigation metadata.
- Manifest section key that resolves the source file.
- JSON path within that file, such as `entries`, `servers` or the document root.
- Multiplicity: collection, single definition or nested record.
- Identity property for collection entries.
- Definition schema.
- Overview list configuration for collection types.
- Common editing metadata.
- Validation rules.
- Reference metadata.
- Optional specialised editor provider.

The editor resolves file paths through the manifest section key rather than assuming filenames. Registrations are code-defined; adding a new content type may require registration and content-loader support, but the common editing framework must not need to be rewritten.

Operations such as create, duplicate and delete apply only to content kinds that support them. Single-object sections edit in place, and nested records are edited through their owning specialised editor or as explicitly registered nested types.

A type without a specialised editor must still be editable through the common framework and advanced JSON mode.

Relationship graph projections are not content type registrations and do not add data to the content pack. They derive read-only node and edge models from the editor's in-memory content documents and reference catalogue.

## 5. Event rules become data-driven

All event-rule definitions must move from C# into JSON.

This includes every rule currently defined in `EventRules.All`, including:

- Tutorial milestones.
- Narrative event rules.
- Hardware-related rules.
- Gameplay evaluation rules.
- Faction invitation evaluation.

There must be no parallel hardcoded collection of production event-rule definitions in C#. Test infrastructure may construct fixture rule definitions in code; the production runtime must load rules from the content pack.

### 5.1 Responsibility separation

Moving rule definitions into JSON does not mean moving the gameplay engine into JSON.

Responsibilities remain divided as follows:

| Responsibility | Owner |
| --- | --- |
| Rule definitions | JSON content |
| Event catalogue and event metadata | Core |
| Effect catalogue and effect metadata | Core |
| Condition catalogue and metadata | Core |
| Rule matching | Core |
| Requirement evaluation | Core |
| Effect definitions and validation | Core |
| Effect implementations | Core |
| Rule execution and ordering | Core |
| Rule persistence and completion tracking | Core |
| Rule authoring UI | Presentation |
| Rule JSON editing | Presentation |

Core remains responsible for all gameplay behaviour. The event, effect and condition catalogues are authoritative in Core and must not be duplicated in Presentation.

### 5.2 Event catalogue

Core must expose a catalogue describing the events that can be used by authored rules. The catalogue provides enough metadata for the editor to construct suitable controls and validate rule definitions without needing to understand individual C# event classes.

For each event type, the catalogue describes:

- Stable event identifier.
- Display name and description.
- Filterable properties.
- Property types, including derived properties such as collection lengths.
- Supported comparison operations per property.
- Optional allowed values or enumerations.
- String comparison options and defaults.
- Whether the property is required or optional in a filter.

Event property names reflect the payload's authored/camelCase property names. Enum values use the same camelCase string identifiers as the rest of the content pack.

Illustrative entries:

| Event | Filterable properties |
| --- | --- |
| `HackCompleted` | `succeeded`, `targetHostname`, `moneyStolen`, `securityAfter`, `experienceGained` |
| `ServerConnected` | `hostname`, `previousHostname` |
| `FileCreated` | `hostname`, `path`, `isDirectory` |
| `ActivityStarted` | `target`, `mode` |
| `CrimeCompleted` | `succeeded`, `crimeId`, `moneyAwarded`, `experienceGained` |
| `ScriptStarted` | `filename`, `hostname`, `threads`, `ramCost` |
| `FileRead` | `hostname`, `path` |
| `ServersDiscovered` | `servers.length` |

The actual catalogue must reflect the events and payload properties supported by Core. Adding a new rule-triggerable event type or filterable property in Core must make it available through the catalogue without requiring the editor to know its implementation class.

Core tests must verify that the catalogue covers every rule-triggerable event and effect and that advertised properties, types and operations match the actual payloads.

### 5.3 Rule definition model

A rule definition supports:

- Stable rule ID, unique within the rule pack.
- Optional `milestone` flag, used for tutorial/progression milestones referenced by narrative conditions.
- One or more trigger events.
- Event-specific filters.
- Optional state requirements.
- Ordered effects.
- Lifetime: `run` or `permanent`.
- Repeatability.
- Tutorial-only restriction.

Multiple trigger events use OR semantics: a matching occurrence of any configured event can trigger the rule.

Filters within one trigger use AND semantics. A single property filter may compare against a single value or a set of values using an explicit membership operation.

An omitted or empty filter list matches every occurrence of the event. Filters operate only on event payload properties exposed by the event catalogue; they do not evaluate game state.

Requirements are evaluated separately from event payload matching. They use Core's condition model and run read-only on the game-owner loop after trigger matching and gating. Rule conditions may reuse the existing `NarrativeCondition` schema (`allOf`, `anyOf`, `not`, `milestoneCompleted`, `dialogueEntryCompleted`, `dialogueChoiceRecorded`, `discoveryRead`, `capabilityAvailable`, `programOwned`) plus rule-eligible conditions from the Core condition catalogue.

The condition catalogue records which contexts allow each condition. The initial rule-specific condition is `factionInvitationEligible`, which preserves the legacy repeatable-rule guard that evaluates whether any faction currently meets invitation requirements.

Rules are evaluated in the order they appear in the `rules` array. The editor must preserve this order and make reordering explicit.

### 5.4 Illustrative JSON definitions

```json
{
  "rules": [
    {
      "id": "tutorial.network.first-hack",
      "milestone": true,
      "trigger": {
        "events": [
          {
            "event": "HackCompleted",
            "filters": [
              {
                "property": "succeeded",
                "operator": "equals",
                "value": true
              }
            ]
          }
        ]
      },
      "lifetime": "run",
      "repeatable": false,
      "tutorialOnly": true,
      "effects": [
        {
          "type": "grantUnlock",
          "unlockId": "files.navigation"
        },
        {
          "type": "grantUnlock",
          "unlockId": "files.read"
        },
        {
          "type": "grantUnlock",
          "unlockId": "files.manage"
        }
      ]
    },
    {
      "id": "rules.evaluate-faction-invitations",
      "trigger": {
        "events": [
          { "event": "SkillLevelGained" },
          { "event": "MoneyEarned" },
          {
            "event": "HackCompleted",
            "filters": [
              { "property": "succeeded", "operator": "equals", "value": true }
            ]
          },
          { "event": "AugmentationInstalled" },
          { "event": "PrestigeCompleted" },
          { "event": "CompanyHired" },
          { "event": "CompanyPromoted" },
          { "event": "CrimeCompleted" }
        ]
      },
      "requirements": {
        "type": "factionInvitationEligible"
      },
      "lifetime": "run",
      "repeatable": true,
      "tutorialOnly": false,
      "effects": [
        { "type": "evaluateFactionInvitations" }
      ]
    }
  ]
}
```

Filter shapes used by existing rules include:

```json
{ "property": "servers.length", "operator": "greaterThan", "value": 0 }
```

```json
{
  "property": "target",
  "operator": "in",
  "values": ["study", "training", "companyWork"]
}
```

```json
{
  "property": "hostname",
  "operator": "equals",
  "value": "n00dles",
  "comparison": "ordinalIgnoreCase"
}
```

The concrete schema defines:

- `equals`, `notEquals`, `in` and numeric/length ordering operators, with the event catalogue restricting which are valid for each property.
- `in` uses a non-empty `values` array; other operators use `value`.
- String comparisons default to ordinal and may opt into `ordinalIgnoreCase` where the catalogue allows it.
- `milestone`, `repeatable` and `tutorialOnly` default to `false`.
- `filters` and `requirements` are optional.
- `lifetime` is required and must be `run` or `permanent`.
- Unknown properties, unknown events, unknown properties on an event, unsupported operators and incompatible values are errors.

This is an illustrative shape. The final schema must be defined against the actual Core event, effect and condition catalogues.

### 5.5 Effect catalogue

Core must expose the supported effect types and their authoring metadata.

The initial catalogue must cover the effects currently supported by `RuleExecutor`:

- `grantUnlock`
- `logEntry`
- `recordDiscovery`
- `queueDialogueScene`
- `evaluateFactionInvitations`

Each effect type describes:

- Stable effect identifier.
- Display name and description.
- Required properties.
- Optional properties.
- Property types and allowed values.
- Reference types for referenced content.

Effect implementations remain in Core.

For example, `evaluateFactionInvitations` continues to invoke the existing gameplay eligibility calculations. The JSON rule only defines when that effect is invoked.

New effect types can be implemented and registered in Core, after which they become available to the editor and JSON validation.

The system must not permit arbitrary method names, executable expressions or C# code in effect definitions.

Content validation rejects references to missing unlocks, narrative entries, discoveries or dialogue entries. Runtime effect validation remains as a defensive last line of defence and keeps the existing rejection codes and ordering for invalid effect objects.

### 5.6 Rule execution semantics

The data-driven implementation must preserve the current execution behaviour:

- Rules are evaluated on the game-owner loop.
- Rules are processed in authored array order for each triggering event.
- Tutorial-only rules are skipped in Freeplay.
- Completed non-repeatable rules are skipped.
- Repeatable rules have no implicit precondition; repeatable gating is expressed through rule requirements.
- Requirements are evaluated read-only on the loop before effect validation.
- Effect validation occurs before applying any effect.
- For non-repeatable rules, completion is recorded before effects are applied.
- `RuleApplied` and effect-related events retain their existing ordering.
- Effects execute in their authored order.
- Events emitted by effects are appended for normal loop processing.
- Existing faction invitation behaviour remains intact.

The legacy global check that skipped every repeatable rule when no faction invitations were eligible must be removed. Its behaviour is represented by the `factionInvitationEligible` requirement on the migrated faction rule.

`ApplyRuleCommand` must resolve rules from the current runtime's loaded content rather than a static `EventRules` table. It retains its existing test/command semantics: apply the named loaded rule using the supplied triggering event without evaluating trigger event matching, while still applying normal tutorial, completion, requirement and effect-validation gates.

Rule definitions must not introduce asynchronous execution or I/O into the game loop.

Rule completion persistence is unchanged: completion records remain rule ID strings in the existing snapshot model. Removing a rule from content leaves any already-recorded completion ID inert rather than invalidating a snapshot.

Milestone IDs are derived from loaded rules marked `milestone: true`. The hardcoded `NarrativeMilestoneIds` validation dependency must be removed so content authors can add, remove and rename milestone rules with content validation following the loaded rule pack.

## 6. Content organisation

Existing content files remain in place.

Event rules are introduced as a dedicated content file:

```text
Content/
├── manifest.json
├── narrative.json
├── event-rules.json
├── activities.json
├── factions.json
├── augmentations.json
├── hardware.json
├── balance.json
├── network.json
└── programs.json
```

The manifest remains the authoritative entry point for loading content. It gains an `eventRules` section pointing at `event-rules.json`.

The editor must use the manifest to discover content files rather than assuming a fixed set of filenames.

Adding `eventRules` and its file requires manifest format version `6`. Earlier manifest versions remain explicitly rejected; no compatibility shim is introduced. The following must be updated together:

- `ContentManifest` and `ContentLoader`.
- Checked-in `manifest.json` and added `event-rules.json`.
- `Scripts/convert-legacy-content.ps1` so it writes format version 6, includes the `eventRules` manifest section and does not omit or overwrite authored rule content.
- Content-loader, golden-content and documentation tests.

Non-JSON assets under `Content/` such as images and video are not content-editor definitions. They remain part of the content root and must be preserved unchanged by publishing.

## 7. Validation

Validation must be shared between structured editing, JSON editing and runtime loading. Core owns authoritative content records, catalogues and validation rules; the Presentation content-loading adapter maps JSON into those records and invokes Core validation; both editor modes use that same path.

The editor distinguishes between:

1. **Definition validation:** Is an individual definition structurally valid?
2. **Reference validation:** Do referenced content IDs exist and have compatible types?
3. **Pack validation:** Is the complete content pack valid?
4. **Runtime validation:** Can Core safely execute the resulting definitions?

### 7.1 Shared diagnostics

All validation produces structured diagnostics containing:

- Severity: error or warning.
- Stable diagnostic code.
- Message.
- Content type, source file and definition ID where applicable.
- JSON path within the definition.
- Line and column when available from JSON text, such as syntax errors and JSON-mode validation.

The JSON editor maps diagnostic paths to locations and selection. Relationship graphs consume the same diagnostics to mark affected nodes and edges. Errors and warnings must be clearly distinguishable. Core validation failures must be wrapped with the source file and JSON location by the content-loading boundary rather than losing context.

### 7.2 General validation

Validation must cover:

- Required properties.
- Property types and allowed values.
- Duplicate IDs.
- Invalid identifiers.
- Invalid references.
- Missing referenced content.
- Invalid collections.
- Unsupported schema versions.
- Invalid cross-content relationships.

### 7.3 Event-rule validation

Event rules must additionally validate:

- Known event types.
- Known filter properties and supported operations for each event.
- Compatible filter values, value sets and comparison modes.
- Valid requirement conditions and condition identifiers.
- Known effect types.
- Required and allowed effect properties.
- Valid references to unlocks, narrative entries, discoveries and dialogue entries.
- Valid lifetime and repeatability values.
- Duplicate rule IDs.
- Invalid or incompatible trigger configurations.
- Milestone references against loaded rules marked as milestones.

Errors must identify the affected rule and the exact JSON path, and line/column where available.

Invalid rules must never silently fall back to a default rule or be ignored without a diagnostic. Invalid content fails content loading with a `ContentLoadException` carrying the affected file, definition and JSON path where available.

## 8. Authoring, publishing and application lifecycle

Editing content and making it available to the game are separate operations.

### 8.1 Authoring surface and content root

The editor receives an explicit writable content root from its host, for example the repository `Content/` directory during development. It must not assume `ContentLoader.DefaultDirectory` (the build output copy) or write into an installed output directory by accident.

The editor is independent of a running game session. Publishing changes the configured content root; it does not hot-replace the content setup captured by a running session. Published content takes effect on a subsequent `ContentLoader` load, normally the next application startup.

If hosted inside a gameplay shell, the editor follows that shell's focused-activity blocking, runtime-replacement document lifecycle, unsaved-change confirmation, theme dictionaries and minimum-window-size requirements. The entry point is host-provided and is not granted as gameplay progression or gated by unlocks.

### 8.2 Editing and publishing workflow

The intended workflow is:

1. Load the content pack from the configured content root.
2. Select a content type.
3. Create or edit definitions.
4. Validate individual definitions.
5. Validate cross-content references.
6. Validate the complete content pack.
7. Review errors and warnings.
8. Publish the validated content.

A content pack containing errors cannot be published. Warnings may be published after explicit review.

### 8.3 Atomic publication

Publishing must never expose a partially written or partially updated pack.

Publishing must:

- Write the complete staged pack to a temporary location outside the active pack.
- Preserve unchanged pack assets.
- Validate the staged pack through the normal content-loading path and Core validation.
- Activate the staged pack atomically, such as by swapping the content-root directory or switching a single activation pointer.
- Ensure a loader observes either the complete previous pack or the complete published pack, never a partial or missing pack.
- Retain the previous pack until activation succeeds so a failed or interrupted publish can recover to the complete previous pack.

Saving individual JSON files directly inside the active pack is not a publish mechanism.

### 8.4 Editor lifecycle

- Dirty documents are tracked per definition/document and are not lost on mode switching or content-type navigation.
- Leaving the editor or closing the application with dirty edits requires confirmation; cancelling preserves state.
- Validation may run asynchronously off the UI thread with cancellation and must never block typing. Stale validation results are discarded.
- The editor does not require the game loop, save services or script runtime.

## 9. Architecture and ownership

The editor must remain a presentation concern and must not become a dependency of Core.

The conceptual architecture is:

```text
NullByte.Presentation
├── Content Editor
│   ├── Common editing framework
│   ├── Type-specific editors
│   ├── Advanced JSON editor
│   ├── Relationship graph views (Nodify, WPF only)
│   └── Validation presentation
│
├── Content Editing Model
│   ├── Lossless content documents
│   ├── Type registrations and schema projection
│   ├── Reference catalogue
│   ├── Graph projections and deterministic layout
│   └── Diagnostics
│
└── Content Loading and Validation
    ├── Manifest and JSON deserialization
    ├── Mapping to Core definitions
    └── Core validation invocation

NullByte.Core
├── Content records and definitions
├── Event catalogue and metadata
├── Effect catalogue and metadata
├── Condition catalogue and evaluator
├── Rule matching
├── Requirement evaluation
├── Effect handlers
├── Rule execution
├── Persistence
└── Content validation
```

This is a logical separation of responsibilities, not a requirement to create additional projects. The production projects remain exactly `NullByte.Core`, `NullByte.ScriptApi`, `NullByte.Scripting` and `NullByte.Presentation`.

Core has no I/O or JSON dependency and does not load content files. The Presentation content-loading boundary remains the sole adapter that converts authored JSON into validated Core definitions. Core must be usable in headless tests and normal gameplay without any editor components. Event, effect and condition catalogues are exposed by Core and projected into editor metadata by Presentation.

Nodify and other WPF UI types remain confined to Presentation views and view code-behind. Relationship graph projections, layout and layout helpers remain WPF/Nodify-free so the existing Enhanced Network Map and the content editor can share pure layout logic without coupling either view to the other.

## 10. Migration of existing event rules

The migration must be test-driven using characterisation tests of the existing C# rules.

Before removing the existing C# definitions, tests must demonstrate that the JSON-driven implementation reproduces their behaviour. Parity tests must run the checked-in JSON pack through the normal content-loading path rather than a special rule loader.

The migration must include every rule currently in `EventRules.All`.

The architecture and gameplay documentation must be updated to describe JSON-authored rules and Core-owned execution rather than C#-authored rule definitions.

### 10.1 Behavioural parity requirements

Tests must verify:

- Identical event trigger matching, including multi-event triggers.
- Identical event filter behaviour, including case-insensitive matching, length comparisons and multi-value membership.
- Identical evaluation order across rules matching the same event.
- Identical effect ordering and event emission ordering.
- Identical one-shot and repeatable semantics.
- Identical repeatable faction-invitation gating now expressed as a requirement.
- Identical Tutorial and Freeplay behaviour.
- Identical run and permanent lifetime behaviour.
- Identical narrative and discovery behaviour.
- Identical hardware rule behaviour.
- Identical faction invitation evaluation.
- Identical persistence and restoration of rule completion.
- Identical rejection behaviour for invalid effects via runtime validation.
- `ApplyRuleCommand` applying loaded rules with its existing behaviour.

The existing C# implementation serves as the behavioural baseline until parity is established. Once migration is complete, the old hardcoded rule definitions, static lookup helpers, its hardcoded repeatable guard and hardcoded milestone list validation must be removed. Core test fixtures provide rule definitions only as test data.

## 11. Implementation phases

The work should be delivered incrementally. Each phase must include relevant tests and documentation updates. Lossless document handling must exist before structured editing is exposed.

| Phase | Deliverable |
| --- | --- |
| F1 | Lossless content document model, common editor framework and loading boundary |
| F2 | Hybrid editing infrastructure, content type registrations, standard content editors and server network graph |
| F3 | Advanced JSON editing and shared validation |
| F4 | Core event/effect/condition catalogues and data-driven rule infrastructure |
| F5 | Migration of all existing event rules to JSON and format version 6 |
| F6 | Dedicated event-rule editor and unlock graph |
| F7 | Cross-content validation and atomic publishing workflow |

### F1 — Foundation and common editor framework

- Establish the lossless content document model, including comments, property order, unknown schema-valid properties and exact scalar values.
- Establish common content navigation and overview behaviour for registered content types.
- Support common metadata and details editing.
- Implement common content operations.
- Establish structured diagnostics and unsaved-change handling.
- Integrate the editor loading boundary with the Core definitions and validation path.

### F2 — Hybrid editing infrastructure

- Introduce content type registrations with manifest section key, JSON path, multiplicity and identity.
- Support specialised editor providers.
- Ensure all content types can fall back to common editing.
- Establish shared reference selection, navigation and editing for collection and single-object content types.
- Introduce WPF/Nodify-free relationship graph projections, deterministic layout helpers and boundary tests, extracting/generalising existing Network Map layout logic where appropriate.
- Add the read-only Nodify server network graph for `network.json` with node/edge diagnostics, navigation to server/connection definitions, isolated-server tray, search, camera and minimap support.

### F3 — Advanced JSON editing

- Add JSON editing to content definitions over the shared backing document.
- Implement syntax highlighting, formatting and autocomplete.
- Integrate schema-aware validation from the shared schema/catalogue metadata.
- Preserve unsupported schema-valid properties, comments and authored structure when switching between modes.
- Map diagnostics to line/column locations.

### F4 — Data-driven rule infrastructure

- Define Core event catalogue metadata and tests aligning it with actual events.
- Define Core effect catalogue metadata.
- Define Core condition catalogue metadata, including the rule-eligible `factionInvitationEligible` condition.
- Add rule definitions and ordered rule list to Core content records and validation.
- Derive milestone IDs from loaded rules marked as milestones and update narrative-condition validation.
- Implement JSON rule loading and mapping through the content loader.
- Implement rule matching, requirement evaluation, effect validation and execution against loaded definitions.
- Resolve `ApplyRuleCommand` from loaded content and update Core test fixtures with rule definitions.
- Preserve existing runtime execution semantics.

### F5 — Event-rule migration

- Convert every existing rule into `Content/event-rules.json`.
- Add characterisation/parity tests driving the checked-in pack through the normal content-loading path.
- Remove hardcoded rule definitions, static lookup helpers and the global repeatable-invitation guard after parity is demonstrated.
- Update the manifest to format version 6 with an `eventRules` section.
- Update `Scripts/convert-legacy-content.ps1` and content-loader tests.
- Update architecture, gameplay and development documentation.

### F6 — Dedicated event-rule editor and unlock graph

Provide structured editing for:

- Rule identity, milestone flag and metadata.
- Trigger events.
- Event-specific filters with catalogue-driven operators and values.
- State requirements using catalogue-driven condition controls.
- Lifetime, repeatability and tutorial-only restrictions.
- Ordered effects.
- References used by effects.
- Rule ordering.

The editor must use the Core catalogues rather than maintaining its own list of event, effect or condition types.

Add the read-only Nodify unlock graph over the content editing model:

- Project unlock sources, unlocks and dependents from rules, programs, hardware, narrative conditions and journal guide entries.
- Lay out sources -> unlocks -> dependents deterministically, exposing cycles, orphans and missing references explicitly.
- Support selection navigation to owning definitions/properties, search, camera controls, minimap and diagnostic markers.
- Keep unlock graph projection/layout WPF/Nodify-free and reuse the shared graph view infrastructure.
- Do not duplicate Core `CapabilityGate` or Presentation unlock-visibility mappings; gameplay gate overlays remain deferred until an authoritative Core catalogue exists.

### F7 — Validation and publishing

- Complete cross-content reference validation.
- Add complete content-pack validation.
- Improve error and warning presentation with structured diagnostics.
- Implement staged, validated, atomic publishing with recovery.
- Ensure invalid packs cannot be published.
- Document the authoring and publishing workflow.

## 12. Acceptance criteria

### Editor

- [ ] Every registered content type is accessible from the editor.
- [ ] Every collection and single-object content type supports common overview and editing functionality appropriate to its multiplicity.
- [ ] Complex content types can provide specialised editing experiences.
- [ ] All definitions can be opened in advanced JSON mode.
- [ ] Structured and JSON editing operate on the same backing content document.
- [ ] Switching modes preserves unsaved changes.
- [ ] Comments, property order, scalar values and unsupported schema-valid properties survive round-trips without loss.
- [ ] Serialisation of unchanged definitions is deterministic and produces stable diffs.
- [ ] Content references can be selected and navigated.
- [ ] Search, sorting and filtering work consistently across overview lists.
- [ ] Validation diagnostics identify the affected definition, JSON path and location where available.
- [ ] Leaving with dirty edits requires confirmation and cancelling preserves state.

### Relationship graphs

- [ ] The server network graph is derived from the in-memory `network.json` content model, not a running game session or runtime queries.
- [ ] Server nodes identify the home server and expose useful authoring fields; connection edges show authored direction and runtime symmetrisation is indicated or validated.
- [ ] Network graph diagnostics cover missing endpoints, self-links and duplicate/reverse-duplicate connections, with diagnostic placeholders that do not silently disappear.
- [ ] The unlock graph is a cross-content view covering unlocks, rules, programs, hardware, journal guides and narrative/dialogue conditions with labelled grant, initial and requirement edges.
- [ ] Unlock graph layouts are deterministic and flow from sources through unlocks to dependents; cycles, orphan unlocks and missing references are visible.
- [ ] Selecting a graph node or edge navigates to its owning definition/property, and graph views consume the shared diagnostic model.
- [ ] Graph projection, layout and view models contain no WPF or Nodify types and have boundary tests.
- [ ] Nodify usage is confined to WPF views/code-behind, reuses the existing 7.3.0 dependency and theme resource keys for dark and light themes, and supports search, pan/zoom, fit, centre and minimap at 1200x800.
- [ ] Graph visual positions and camera state are not written into content JSON.
- [ ] The runtime Enhanced Network Map remains independent of the content editor and its documents.
- [ ] Gameplay gate overlays are not added to the unlock graph until an authoritative Core unlock-gate catalogue exists.

### Event rules

- [ ] Every rule currently defined in `EventRules.All` exists in `Content/event-rules.json`.
- [ ] No hardcoded production event-rule definition collection or static lookup remains in C#.
- [ ] Core exposes event, effect and condition catalogue metadata.
- [ ] Catalogue coverage tests align advertised events, properties and effects with Core payloads and implementations.
- [ ] The editor discovers supported event, effect and condition types through those catalogues.
- [ ] Event filters are validated against the selected event type, including operators, values and comparison modes.
- [ ] Requirements and ordered effects are supported.
- [ ] The legacy repeatable faction-invitation guard is represented by a requirement rather than a global executor rule.
- [ ] Rule lifetime, repeatability and tutorial-only restrictions are supported.
- [ ] Milestone IDs are derived from loaded rules marked as milestones.
- [ ] Rule array order is preserved and respected during evaluation.
- [ ] Existing rule execution, completion, persistence and `ApplyRuleCommand` behaviour is preserved.
- [ ] No arbitrary executable code can be authored through rule definitions.

### Runtime and architecture

- [ ] The content loader and Core execute content without the editor.
- [ ] Core remains independent of Presentation, JSON loading and I/O.
- [ ] Invalid content fails validation rather than silently falling back.
- [ ] The manifest remains the authoritative content entry point and rejects unsupported format versions.
- [ ] The manifest is format version 6 with an `eventRules` entry; earlier versions are rejected.
- [ ] Publishing stages, validates and atomically activates a complete pack and recovers the previous pack on failure.
- [ ] Existing gameplay tests pass.
- [ ] New migration parity tests pass.
- [ ] Living architecture, gameplay and development documentation reflects the new design.

## 13. Risks and design constraints

### Structured editor coverage

A structured editor may initially not support every possible JSON construct. The JSON editor must remain available, and switching modes must never destroy valid content. The lossless document model is the foundation for this guarantee and must exist before structured editing is exposed.

### Graph surface reuse

Nodify is already used by the Enhanced Network Map. The editor's graph views must reuse the read-only editor pattern, theme keys and pure layout logic rather than creating a parallel graph stack. Nodify/WPF types must not leak into view models or graph projections. Both graphs must remain usable with large networks/unlock sets through deterministic layout, search, stable selection/camera and minimap navigation.

### Unlock graph scope

The unlock graph is derived from authored content references only in its initial scope. Gameplay gates live in Core (`CapabilityGate` and related checks) and Presentation unlock visibility; duplicating those mappings in the graph would drift. A gameplay gate overlay requires a Core-owned unlock-gate catalogue and is a separate extension.

### Catalogue consistency

The event, effect and condition catalogues are authoritative in Core. Presentation projects them into schema/editor metadata and must not maintain duplicate lists. Core tests must detect drift between catalogue metadata and actual event payloads, effect types and condition evaluators.

### Repeatable rule semantics

The legacy executor contains an implicit faction-invitation precondition on all repeatable rules. Migration must move that behaviour into explicit rule requirements and test repeatable rules both with and without the requirement.

### Round-trip safety

Structured editing and JSON editing must never silently discard comments, valid unknown properties or scalar formatting. Round-trip tests must cover every content file, including `balance.json` comments.

### Publication safety

A content pack spans multiple files. Validation alone does not prevent partial writes, so publishing must stage, validate and activate a complete pack atomically with recovery of the previous pack.

### Content root and runtime lifecycle

The editor must not confuse the repository/authoring content root with the build-output copy loaded by the running application. Published changes take effect on the next content load, not by hot-swapping the running session; the workflow and UI must make this clear.

### Behavioural regressions

The existing event rules influence progression, narrative, hardware and faction invitations. Migration must preserve their ordering, timing, repeatable gating and `ApplyRuleCommand` behaviour, not merely their individual effect lists.

### Content format evolution

Changes to event-rule schemas must follow the same explicit versioning and fail-fast validation principles as the rest of the content pack. Adding the rule file and manifest section is a format-version change; the converter script and checked-in pack must be updated with it.
