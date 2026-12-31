# Content Editor

**Status:** Proposed  
**Owning projects:** `NullByte.Presentation`, `NullByte.Core`  
**Content location:** `Content/`  
**Scope:** A unified editor for all authored game content, including migration of all event-rule definitions from C# into JSON.

## 1. Context and goals

NullByte uses JSON content files to define much of the game's world, progression, narrative and gameplay configuration. Editing this content currently requires manually understanding the file formats and their relationships.

The goal is to provide a simple content editor that makes it possible to create, inspect and modify all authored game content without requiring direct JSON editing for ordinary tasks.

The editor must support different kinds of content without forcing every type into an identical editing experience. Simple content should be easy to edit, while complex content should receive specialised interfaces.

All event-rule definitions currently embedded in C# must also become authored content. The runtime execution of rules and their effects remains in C#.

### 1.1 Goals

- Provide one editor for every supported content type.
- Make structured editing the normal workflow.
- Provide specialised editing experiences where they improve usability.
- Support direct JSON editing for advanced users.
- Make content relationships and references easy to navigate.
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

## 2. Editor architecture

The editor uses a **hybrid architecture** consisting of three complementary editing experiences.

### 2.1 Common editing framework

Every content type uses the same basic framework wherever applicable:

- Content navigation and selection.
- Overview lists.
- Search, filtering and sorting.
- Create, duplicate and delete operations.
- Common metadata editing.
- Content reference selection.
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

Structured and JSON editing must operate on the same underlying content definition.

They must not maintain separate competing representations.

Switching between editing modes must preserve unsaved changes.

If JSON contains valid properties that the structured editor does not understand, those properties must be preserved. The editor must never silently discard authored data when switching modes.

If a JSON definition cannot be represented by the structured editor, the editor must explain why and allow the user to continue in JSON mode.

## 3. Content navigation and organisation

The editor provides a navigation area containing all registered content types.

Selecting a type opens its overview list. Selecting an item opens its details.

The standard layout is:

1. **Content navigation:** Select the content type.
2. **Overview:** Browse and select definitions.
3. **Details:** Edit the selected definition.
4. **Advanced mode:** Open the selected definition in JSON.

Each overview list should expose the fields most useful for identifying and comparing its entries.

Common list functionality includes:

- Search by name or ID.
- Sorting by relevant columns.
- Filtering where useful.
- Creating new entries.
- Duplicating existing entries.
- Deleting entries with confirmation.

The editor must discover available content through the content manifest and registered content types. It must not depend on a hardcoded list of JSON filenames.

## 4. Content type registration

The editor should support extensibility through registered content types and editor providers.

A content type registration describes:

- Stable content type identifier.
- Display name and navigation metadata.
- Source file or content location.
- Definition schema.
- Overview list configuration.
- Common editing metadata.
- Validation rules.
- Reference metadata.
- Optional specialised editor provider.

The common framework should not need to be rewritten when a new content type is added.

A type without a specialised editor must still be editable through the common framework and advanced JSON mode.

## 5. Event rules become data-driven

All event-rule definitions must move from C# into JSON.

This includes every rule currently defined in `EventRules.All`, including:

- Tutorial milestones.
- Narrative event rules.
- Hardware-related rules.
- Gameplay evaluation rules.
- Faction invitation evaluation.

There must be no parallel hardcoded collection of event-rule definitions in C#.

### 5.1 Responsibility separation

Moving rule definitions into JSON does not mean moving the gameplay engine into JSON.

Responsibilities remain divided as follows:

| Responsibility | Owner |
| --- | --- |
| Rule definitions | JSON content |
| Event types and event metadata | Core |
| Rule matching | Core |
| Requirement evaluation | Core |
| Effect definitions and validation | Core |
| Effect implementations | Core |
| Rule execution and ordering | Core |
| Rule persistence and completion tracking | Core |
| Rule authoring UI | Presentation |
| Rule JSON editing | Presentation |

Core remains responsible for all gameplay behaviour.

### 5.2 Event catalogue

Core must expose a catalogue describing the events that can be used by authored rules.

The catalogue provides enough metadata for the editor to construct suitable controls and validate rule definitions without needing to understand individual C# event classes.

For each event type, the catalogue describes:

- Stable event identifier.
- Display name and description.
- Available filterable properties.
- Property types.
- Supported comparison operations.
- Optional values or enumerations.
- Whether a property is required or optional.

Illustrative entries:

| Event | Filterable properties |
| --- | --- |
| `HackCompleted` | `succeeded`, `hostname`, `moneyTransferred` |
| `ServerConnected` | `hostname` |
| `FileCreated` | `filename`, `path`, `hostname`, `isDirectory` |
| `ActivityStarted` | `target` |
| `CrimeCompleted` | `succeeded`, `crimeId`, `reward` |
| `ScriptStarted` | `filename`, `hostname`, `threads`, `ramCost` |

The actual catalogue must reflect the events and payload properties supported by Core.

Adding a new event type or filterable property in Core should make it available to the editor through the catalogue, without requiring the editor to know its implementation class.

### 5.3 Rule definition model

A rule definition must support:

- Stable rule ID.
- One or more trigger events.
- Event-specific filters.
- Optional state requirements.
- Ordered effects.
- Lifetime.
- Repeatability.
- Tutorial-only restrictions.

Multiple trigger events use OR semantics by default: a matching occurrence of any configured event can trigger the rule.

Filters within one trigger use AND semantics unless a specific condition explicitly defines otherwise.

Requirements are evaluated separately from event payload matching.

### 5.4 Illustrative JSON definition

```json
{
  "id": "tutorial.network.first-hack",
  "trigger": {
    "events": [
      {
        "event": "HackCompleted",
        "filters": {
          "succeeded": true
        }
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
    }
  ]
}
```

This is an illustrative shape. The final schema must be defined against the actual Core event and effect catalogues.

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

### 5.6 Rule execution semantics

The data-driven implementation must preserve the current execution behaviour:

- Rules are evaluated on the game-owner loop.
- Tutorial-only rules are skipped in Freeplay.
- Completed non-repeatable rules are skipped.
- Repeatable rules can run again when their trigger conditions are met.
- Effect validation occurs before applying effects.
- Effects execute in their authored order.
- Non-repeatable completion is recorded before effects are applied.
- `RuleApplied` and effect-related events retain their existing ordering.
- Existing faction invitation behaviour remains intact.

Rule definitions must not introduce asynchronous execution or I/O into the game loop.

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

The manifest remains the authoritative entry point for loading content.

The editor must use the manifest to discover content files rather than assuming a fixed set of filenames.

The introduction of `event-rules.json` must follow the existing content format-versioning policy. The version must only be incremented if the schema change requires it, and compatibility behaviour must be explicit.

## 7. Validation

Validation must be shared between structured editing, JSON editing and runtime loading wherever possible.

The editor must distinguish between:

1. **Definition validation:** Is an individual definition structurally valid?
2. **Reference validation:** Do referenced content IDs exist and have compatible types?
3. **Pack validation:** Is the complete content pack valid?
4. **Runtime validation:** Can Core safely execute the resulting definitions?

### 7.1 General validation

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

### 7.2 Event-rule validation

Event rules must additionally validate:

- Known event types.
- Valid filter properties for each event.
- Compatible filter values and comparison operations.
- Valid requirement definitions.
- Known effect types.
- Required effect properties.
- Valid references to unlocks, narrative entries, discoveries and dialogue.
- Valid lifetime and repeatability values.
- Duplicate rule IDs.
- Invalid or incompatible trigger configurations.

Errors must identify the affected rule and, where possible, the exact JSON location.

Invalid rules must never silently fall back to a default rule or be ignored without a diagnostic.

## 8. Editing and publishing workflow

Editing content and making it available to the game are separate operations.

The intended workflow is:

1. Load the content pack.
2. Select a content type.
3. Create or edit definitions.
4. Validate individual definitions.
5. Validate cross-content references.
6. Validate the complete content pack.
7. Review errors and warnings.
8. Publish the validated content.

The editor must clearly distinguish errors from warnings.

A content pack containing errors cannot be published.

Publishing must not partially apply an invalid content pack.

The precise publishing mechanism should follow the existing content-loading and runtime replacement architecture rather than introducing a separate runtime content system.

## 9. Architecture and ownership

The editor must remain a presentation concern and must not become a dependency of Core.

The conceptual architecture is:

```text
NullByte.Presentation
├── Content Editor
│   ├── Common editing framework
│   ├── Type-specific editors
│   ├── Advanced JSON editor
│   └── Validation presentation
│
├── Content Editing Model
│   ├── Content definitions
│   ├── Type registrations
│   ├── Schema metadata
│   ├── Event catalogue
│   ├── Effect catalogue
│   ├── Reference catalogue
│   └── Diagnostics
│
└── Content Loading and Validation
    ├── JSON deserialization
    ├── Schema validation
    ├── Cross-content validation
    └── Core definition mapping

NullByte.Core
├── Content records and definitions
├── Event definitions and metadata
├── Rule matching
├── Requirement evaluation
├── Effect catalogue and handlers
├── Rule execution
└── Persistence
```

This is a logical separation of responsibilities, not a requirement to create additional projects.

Core must remain usable in headless tests and normal gameplay without any editor components.

The existing content-loading boundary remains responsible for converting authored JSON into validated Core definitions.

## 10. Migration of existing event rules

The migration must be test-driven.

Before removing the existing C# definitions, tests must demonstrate that the JSON-driven implementation reproduces their behaviour.

The migration must include every rule currently in `EventRules.All`.

The architecture documentation must be updated to describe JSON-authored rules and Core-owned execution rather than C#-authored rule definitions.

### 10.1 Behavioural parity requirements

Tests must verify:

- Identical event trigger matching.
- Identical event filter behaviour.
- Identical effect ordering.
- Identical one-shot and repeatable semantics.
- Identical Tutorial and Freeplay behaviour.
- Identical run and permanent lifetime behaviour.
- Identical narrative and discovery behaviour.
- Identical hardware rule behaviour.
- Identical faction invitation evaluation.
- Identical persistence and restoration of rule completion.
- Identical rejection behaviour for invalid effects.

The existing C# implementation serves as the behavioural baseline until parity is established.

Once migration is complete, the old hardcoded rule definitions and helper methods must be removed.

## 11. Implementation phases

The work should be delivered incrementally.

| Phase | Deliverable |
| --- | --- |
| F1 | Common editor framework and content loading |
| F2 | Hybrid editing infrastructure and standard content editors |
| F3 | Advanced JSON editing and shared validation |
| F4 | Core event/effect catalogues and data-driven rule infrastructure |
| F5 | Migration of all existing event rules to JSON |
| F6 | Dedicated event-rule editor |
| F7 | Cross-content validation and publishing improvements |

Each phase must include relevant tests and documentation updates.

### F1 — Common editor framework

- Establish common content navigation and overview behaviour.
- Support common metadata and details editing.
- Implement common content operations.
- Establish shared diagnostics and unsaved-change handling.

### F2 — Hybrid editing infrastructure

- Introduce content type registration.
- Support specialised editor providers.
- Ensure all content types can fall back to common editing.
- Establish shared reference selection and navigation.

### F3 — Advanced JSON editing

- Add JSON editing to content definitions.
- Implement syntax highlighting, formatting and autocomplete.
- Integrate schema-aware validation.
- Preserve unsupported properties when switching between modes.
- Ensure both editing modes share the same content model.

### F4 — Data-driven rule infrastructure

- Define Core event catalogue metadata.
- Define Core effect catalogue metadata.
- Introduce JSON rule definitions and loading.
- Implement rule matching and execution against loaded definitions.
- Preserve existing runtime execution semantics.

### F5 — Event-rule migration

- Convert every existing rule into JSON.
- Add migration parity tests.
- Remove hardcoded rule definitions after parity is demonstrated.
- Update content manifest and architecture documentation as required.

### F6 — Dedicated event-rule editor

Provide structured editing for:

- Rule identity and metadata.
- Trigger events.
- Event-specific filters.
- State requirements.
- Lifetime and repeatability.
- Tutorial-only restrictions.
- Ordered effects.
- References used by effects.

The editor must use the Core catalogues rather than maintaining its own list of event and effect types.

### F7 — Validation and publishing

- Complete cross-content reference validation.
- Add complete content-pack validation.
- Improve error and warning presentation.
- Ensure invalid packs cannot be published.
- Document the authoring and publishing workflow.

## 12. Acceptance criteria

### Editor

- [ ] Every registered content type is accessible from the editor.
- [ ] Every content type supports common overview and editing functionality.
- [ ] Complex content types can provide specialised editing experiences.
- [ ] All definitions can be opened in advanced JSON mode.
- [ ] Structured and JSON editing operate on the same underlying definition.
- [ ] Switching modes preserves unsaved changes.
- [ ] Unsupported JSON properties are not silently discarded.
- [ ] Content references can be selected and navigated.
- [ ] Search, sorting and filtering work consistently across overview lists.
- [ ] Validation diagnostics identify the affected definition and location.

### Event rules

- [ ] Every rule currently defined in `EventRules.All` exists in JSON.
- [ ] No hardcoded event-rule definition collection remains in C#.
- [ ] Core exposes event and effect catalogue metadata.
- [ ] The editor discovers supported event and effect types through those catalogues.
- [ ] Event filters are validated against the selected event type.
- [ ] Requirements and ordered effects are supported.
- [ ] Rule lifetime, repeatability and tutorial-only restrictions are supported.
- [ ] Existing rule execution behaviour is preserved.
- [ ] Existing rule completion and persistence behaviour is preserved.
- [ ] No arbitrary executable code can be authored through rule definitions.

### Runtime and architecture

- [ ] Core can load and execute content without the editor.
- [ ] Core remains independent of Presentation.
- [ ] Invalid content fails validation rather than silently falling back.
- [ ] The manifest remains the authoritative content entry point.
- [ ] The content format version is handled explicitly.
- [ ] Existing gameplay tests pass.
- [ ] New migration parity tests pass.
- [ ] Living architecture and gameplay documentation reflects the new design.

## 13. Risks and design constraints

### Structured editor coverage

A structured editor may initially not support every possible JSON construct. The JSON editor must remain available, and switching modes must never destroy valid content.

### Catalogue consistency

The event and effect catalogues must be the authoritative source for editor choices and validation. Duplicating these definitions in Presentation would create drift.

### Runtime safety

Data-driven rules must not become an escape hatch for arbitrary gameplay logic. The runtime must continue to execute only registered and validated effects.

### Behavioural regressions

The existing event rules influence progression, narrative, hardware and faction invitations. Migration must preserve their ordering and timing, not merely their individual effect lists.

### Content format evolution

Changes to event-rule schemas must follow the same explicit versioning and fail-fast validation principles as the rest of the content pack.
