# Visual Architecture Documentation

**Status:** In progress  
**Working branch:** `feature/visual-architecture-documentation`

This documentation explains how NullByte is implemented, using diagrams grounded in the current source code. It covers both the structure of the codebase and the runtime flows that make gameplay happen.

The diagrams are implementation documentation, not target architecture proposals. If the code and an existing prose document disagree, inspect the implementation and record the discrepancy rather than silently presenting the intended design as implemented.

## Milestones

Milestones are completed in order unless a dependency or review identifies a reason to adjust the sequence. A milestone is complete only after its diagrams have been checked against the relevant implementation and reviewed.

| ID | Milestone | Scope and deliverable | Status |
|---|---|---|---|
| M1 | Codebase inventory | Inventory projects, folders, major classes, services, entry points and existing architecture documentation. | Complete |
| M2 | Architecture overview | High-level component map and dependency diagrams. | Complete |
| M3 | Component breakdown | Component responsibilities, public boundaries, interactions and important internal collaborators. | Complete |
| M4 | State ownership | Identify authoritative mutable state, immutable views, snapshots and state transition boundaries. | Complete |
| M5 | Main game loop | Explain the owner thread, wait/wake behavior, clock, fixed-step simulation, command/query mailbox, batching, commit and publication lifecycle. | Complete |
| M6 | Script compilation | Trace script source from virtual file loading through parsing, source generation, Roslyn compilation, diagnostics and assembly output. | Complete |
| M7 | Script execution | Trace script hosting, load context, Script API adapter, actor identity, game commands/queries, asynchronous operations, cancellation and terminal notifications. | Complete |
| M8 | Gameplay flows | Document major player actions, including discovery, connections, hacking, programs, purchasing, activities and advancement. | Complete |
| M9 | Cloud server flow | Document cloud-server behavior, legacy compatibility, current implementation gap and integration requirements. | Complete — implementation gap documented |
| M10 | Persistence | Explain snapshot capture, validation, serialization, restoration, runtime replacement and interactions with active scripts/operations. | Complete |
| M11 | Cross-check and reconciliation | Validate diagrams against source and tests; resolve inaccuracies and explicitly record any implementation/documentation mismatches. | Complete |
| M12 | Documentation integration | Finalize navigation and integrate the material with the repository's generated documentation/wiki workflow. | Complete |

- [M1 — Codebase inventory](inventory.md)\n- [M2 — Architecture overview](overview.md)
- [M3 — Component breakdown](components.md)
- [M4 — State ownership](state-ownership.md)
- [M5 — Main game loop](game-loop.md)
- [M6 — Script compilation](script-compilation.md)
- [M7 — Script execution](script-execution.md)
- [M8 — Gameplay flows](gameplay-flows.md)
- [M9 — Cloud server flow](cloud-server-flow.md)\n- [M10 — Persistence](persistence.md)\n- [M11 — Cross-check and reconciliation](reconciliation.md)\n- [M12 — Documentation integration](integration.md)

## Visual conventions

Use these conventions consistently across diagrams. Color is supplementary: every node must also have a clear label or shape so that meaning survives grayscale rendering and color-vision differences.

### Color semantics

| Color | Meaning | Typical examples |
|---|---|---|
| Blue | Presentation and external input/output | WPF views, view models, terminal, user input, external integrations |
| Green | Gameplay behavior and authoritative game state | Commands, gameplay rules, state transitions, simulation |
| Purple | Runtime orchestration and lifecycle | Game loop, scheduler, mailbox, script host, session coordination |
| Grey | Supporting or technical infrastructure | Persistence, content loading, serialization, filesystem adapters |
| Amber | Asynchronous boundary or waiting point | Tasks, operation completion, event subscriptions, cancellation/waiting |
| Red | Rejection, failure or exceptional path | Validation failure, compilation errors, command rejection, execution failure |

A color should represent the node's architectural role, not its current status or importance. Avoid using color alone to communicate success/failure; label the path or node explicitly.

### Node and boundary semantics

- **Rounded rectangle:** component, class, service or process. Label with its concrete code name; add the project or namespace where useful.
- **Document shape:** authored content, script source, snapshot or other data artifact.
- **Cylinder:** persistent storage or a durable data store. Do not use for ordinary in-memory state.
- **Solid enclosing boundary:** project or runtime ownership boundary. Label the boundary.
- **Dashed enclosing boundary:** external system or dependency outside the boundary being explained.
- **Decision diamond:** conditional branch. Label the condition and name outgoing paths.
- **Start/end marker:** lifecycle entry or terminal outcome.

Do not imply that a folder is a runtime component. Use a folder grouping only in diagrams specifically about repository organization.

### Connector and flow semantics

| Connector | Meaning |
|---|---|
| Solid arrow | Direct call, dispatch or control flow; label the operation where useful |
| Dashed arrow | Event, notification or other decoupled communication |
| Dotted arrow | Data dependency, read/reference relationship or configuration input |
| Double-headed arrow | Explicit bidirectional protocol or request/response relationship; avoid for generic interaction |
| Amber arrow or boundary | Asynchronous hand-off, await, wait or cancellation coordination |

Label arrows with the concrete command, method, event, query or data being passed whenever known. Do not use an undirected line for a dependency whose direction is known.

### Flow-diagram requirements

Gameplay and lifecycle diagrams should make these distinctions visible:

1. **Initiator:** player input, UI action, script, timer or system event.
2. **Control path:** which components call or dispatch to which others.
3. **State ownership:** which component owns the mutable state being changed.
4. **Asynchronous work:** where execution yields, waits, resumes or can be canceled.
5. **Outcome:** success, rejection, failure and relevant emitted events or published views.

Use swimlanes or explicit project/component boundaries when a flow crosses projects or threads. Show thread/ownership boundaries when they affect correctness. Avoid collapsing validation, mutation and publication into one generic “process” step.

### Diagram format

- Use Mermaid source in Markdown so diagrams remain reviewable and version controlled.
- Prefer flowcharts for control flow, sequence diagrams for time-ordered interactions, and class/entity-style diagrams only when they clarify ownership or relationships.
- Keep each diagram focused on one question. Split large flows into linked diagrams rather than making one unreadable overview.
- Include a short explanation of what the diagram covers and cite the important implementation files with repository-relative links.
- Mark uncertain or not-yet-verified details explicitly; do not infer behavior from names alone.

## Working method

1. Inspect the current implementation on the feature branch's base and record the source files used.
2. Draft diagrams and explanations from the code.
3. Cross-check important paths against tests and callers.
4. Review the diagrams for correctness and readability.
5. Update the milestone status here as work is reviewed and completed.

No generated wiki files should be edited manually. The repository's documentation workflow remains the source of wiki generation.
