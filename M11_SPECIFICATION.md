# M11 — External Integrations (Historical Specification)

> **Historical record — M11 completed and accepted on 2026-12-17.** This document preserves the approved design, implementation sequence, deliberate deferrals and acceptance evidence. It is no longer a living specification; current implementation and support guidance are maintained in `CODEBASE.md`, `NullByte.vscode/README.md` and the source code.

**Milestone status:** Complete  
**Target milestone:** M11  
**Implementation branch:** `feature/m11-external-integrations`  
**Implemented protocol:** `nullbyte.external` version 1.3

## 1. Purpose

M11 introduces a supported application-level integration boundary so external development tools can work with a running NullByte game without depending on the WPF presentation layer.

The first client is a **new VS Code extension implementation**. The existing extension is reference material only: its workflows and useful UX may be reviewed, but its source, dependencies, and protocol assumptions are not carried forward.

The integration is intended to be reusable by future external tools. It is not a general-purpose remote-control API and is not exposed beyond the local machine.

A key requirement is that the integration has its own runtime lifecycle: it can be started, stopped and restarted while a game session is already running. None of these operations may require restarting the game.

## 2. Goals

- Define a documented, versioned JSON protocol over WebSocket.
- Keep protocol contracts independent of WPF and mutable Domain state.
- Represent external integration requests with a distinct `Integration` actor kind, without coupling actor identity to VS Code.
- Host the integration in the application process, with transport and runtime adapters outside Core.
- Allow the integration to be started, stopped and restarted independently while playing.
- Support a VS Code editing workflow for game-hosted script files.
- Reuse the existing Core file operations and Scripting language services rather than reimplementing game rules or compilation in the extension.
- Support script execution through the same game-owned process lifecycle used by in-game scripting.
- Test protocol contracts and lifecycle without starting WPF.
- Replace the old extension with a clean TypeScript/VS Code implementation.

## 3. Non-goals

- Remote/network access; the listener is loopback-only.
- Exposing arbitrary game commands, Domain entities, save data, or internal runtime objects.
- Making VS Code a second scripting runtime or compiler.
- Reusing the WPF editor's view models or controls.
- Preserving the old extension's implementation or its protocol.
- A general-purpose debugger, breakpoint engine, or operating-system process model.
- Supporting multiple independent game instances from one extension session in the first release.

## 4. Architecture and ownership

The intended dependency direction is:

```text
VS Code extension (TypeScript)
        | WebSocket + JSON
        v
Infrastructure integration host and WebSocket transport
        |
        v
Core integration contracts / application services
        |
        +--> Core file operations
        +--> Scripting language services
        +--> Scripting process lifecycle
```

Responsibilities:

- **NullByte.Core:** owns transport-independent integration contracts, request models, response models, session abstractions and application-facing use cases. It must not reference WebSocket, ASP.NET Core, WPF, or the extension.
- **NullByte.Infrastructure:** hosts the loopback WebSocket endpoint, handles JSON serialization, authentication, connection lifecycle and adapts protocol requests to Core contracts. The host must expose an explicit asynchronous runtime lifecycle (start/stop), rather than being inseparably tied to process startup/shutdown.
- **NullByte.Scripting:** remains responsible for compilation, language intelligence, script execution and process lifecycle. It exposes these through existing or newly defined application-facing adapters; it does not know about WebSocket or VS Code.
- **NullByte.Presentation:** composes the integration host and provides the in-game/application control that starts, stops and restarts it while the game is running. It does not own protocol behavior or expose presentation types. Application shutdown must stop the host as a final cleanup, but application startup must not be the only opportunity to start it.
- **VS Code extension:** owns VS Code commands, editor integration, document synchronization, language-client UX, diagnostics presentation and connection/reconnection UX.

No mutable Domain object crosses the integration boundary. All data crossing it is an explicit immutable DTO or protocol value.

### 4.1 Actor identity

External requests must execute under a distinct `Integration` actor kind, added alongside the existing `Terminal`, `Ui`, `Script` and `System` kinds. The actor kind describes the source of the action, not the specific client application: do not introduce a VS-Code-specific actor kind. The actor identifier should identify the integration client or session so actions can be attributed and audited.

The `Integration` actor must be subject to explicit actor policies. It must not inherit UI permissions implicitly or bypass existing authorization, capability, RAM, path-validation or process-ownership rules. When an integration request launches a script, the launched process continues to execute under the `Script` actor kind; the initiating integration identity should be retained as attribution where the existing process model supports it. The integration host's own lifecycle management is an application/system responsibility and must not be confused with a client-originated `Integration` action.

## 5. Transport and local discovery

### 5.1 Transport

Use WebSocket with UTF-8 JSON messages. When started, the server binds only to the loopback interface and chooses an available ephemeral port. The protocol is message-oriented; each JSON message is one complete protocol envelope.

The transport currently enforces fixed defensive limits: a 16 KiB HTTP handshake, a 1 MiB WebSocket message, at most eight concurrent TCP/WebSocket connection handlers, one active initialized client session, and at most 32 concurrent requests within that session. These are implementation constants, not user-configurable settings. Malformed JSON, invalid envelopes and unsupported protocol versions are rejected without terminating the game.

### 5.2 Discovery and authentication

While the integration is running, the game publishes a local discovery document in the current user's local application-data directory. It contains:

- Protocol identifier and supported protocol version.
- Loopback WebSocket URI and selected port.
- A cryptographically random per-process/per-start bearer credential.
- Game instance identifier and process start identity, sufficient to detect stale discovery data.

The discovery document must be created atomically, protected with current-user-only filesystem permissions where supported, and removed when the integration is stopped or during orderly application shutdown. Startup must safely replace stale data only after validating that it does not belong to a live integration instance. A stopped integration must not leave a discovery document that appears connectable.

Each integration start creates a fresh endpoint/session and fresh credential. A restart invalidates the previous credential and endpoint; clients must rediscover and authenticate again.

The extension reads this document to connect. The credential is sent as part of the WebSocket authentication handshake and must never be logged. The server rejects unauthenticated clients before accepting protocol requests. The listener must reject non-loopback origins/addresses and must not accept connections from remote interfaces.

The native VS Code extension-host client may omit the `Origin` header. If an Origin is supplied, it must be an absolute HTTP(S) origin whose host is loopback (`localhost`, `127.0.0.1` or `::1`); all other origins are rejected. The Origin check is defense in depth and does not replace bearer authentication or loopback socket binding. Discovery and lock files inherit the current user's local application-data permissions on Windows; Unix permissions are explicitly restricted to the current user.

## 6. Protocol envelope and versioning
A client begins each connection with an `initialize` request. It negotiates the protocol identifier and major/minor version in `params`:

```json
{
  "requestId": "initialize-1",
  "method": "initialize",
  "params": {
    "protocolId": "nullbyte.external",
    "protocolVersion": { "major": 1, "minor": 0 }
  }
}
```

A successful response returns the negotiated protocol version, game instance identifier, a `gameReady` boolean and a `capabilities` array. `gameReady` is true when the active game exposes a connected player workspace; it is false when no workspace is currently available. `capabilities` lists the protocol methods supported by this host (it describes integration features, not progression unlocks in the game). A protocol identifier or major-version mismatch returns a structured error and does not initialize the session. A newer client minor version negotiates down to the highest minor version supported by the server.

After initialization, each request envelope contains:

- A request identifier unique within the connection.
- Method name.
- Method-specific parameters.

Every response echoes the request identifier and contains either a result or a structured error. Client notifications are not supported. Protocol 1.1 adds server-initiated notifications; clients must accept notification envelopes without a request identifier and ignore unknown notification methods.

The initial method surface is:

| Method | Purpose |
| --- | --- |
| `ping` | Verify that the initialized session is responsive. |
| `workspace.get` | Return the player's current server and working directory. |
| `servers.list` | List every server discovered by the player, including its stable ID, hostname and current-server flag. |
| `files.list` | List one directory on a discovered server. |
| `files.read` | Read a file on a discovered server. |
| `files.write` | Save a file using an expected modification timestamp or create-only expectation. |
| `files.createDirectory` | Create a directory on a discovered server. |
| `files.delete` | Delete a file or directory using game-defined semantics. |
| `files.rename` | Rename or move a file or directory on the supported virtual filesystem. |
| `language.ramCost` | Analyze the current script snapshot and return RAM cost and analysis errors. |
| `scripts.run` | Launch a script through the game-owned process lifecycle with an explicit argument list. |
| `files.changed` (notification) | Notify the client when a virtual file or directory is created, changed or deleted in the game. |
| `workspace.reset` (notification) | Notify the client when the active game session is replaced; the client refreshes workspace and language state. |
| `language.completion` | Request C# completions from the game scripting language service. |
| `language.hover` | Request symbol Quick Info. |
| `language.signatureHelp` | Request signature help. |
| `language.definition` | Request a symbol definition location. |
| `language.diagnostics` | Return compiler, script-analyzer and include-resolution diagnostics for the submitted source snapshot. |

`files.changed` notifications carry the game event sequence, server ID, hostname, virtual path, change kind (`created`, `changed`, `deleted`) and directory flag. `workspace.reset` is emitted when `IGameSession` replaces its active runtime. Notifications are sent only after initialization and are scoped to the active client session. They are not replayed after reconnect; the client performs a full refresh on reconnect. Sends are serialized with ordinary responses.

All filesystem operations (list, read, write, create directory, delete and rename/move) are submitted through actor-controlled Core application operations. They are constrained by the existing file capability policy and game filesystem semantics; writes use optimistic concurrency and must not silently overwrite an externally modified file. Language requests use immutable source snapshots and the existing scripting language service. Protocol 1.2 adds `language.diagnostics`; the host advertises it only to clients that negotiate minor version 2 or later. Protocol 1.3 adds `files.createDirectory`, `files.delete`, `files.rename` and `scripts.run`; these capabilities are advertised only to clients that negotiate minor version 3 or later. Rename/move is limited to one server and never replaces an existing destination, regardless of the client's overwrite request. Delete accepts an explicit recursive flag, and the root directory cannot be deleted or moved. The request carries `serverId`, `documentId`, `fileName`, `sourceText`, `documentVersion` and `openDocuments`. The response is an array of diagnostics with `id`, `message`, string `severity` (`error` or `warning`), 1-based `line`/`column`, optional `file`, and 1-based `endLine`/`endColumn`. Diagnostics include Roslyn compiler errors/warnings, script safety-analyzer findings, include-resolution errors and source ranges, using the same unsaved primary buffer and included-file snapshot as other language requests.

The protocol must define:
- Stable error codes and human-readable messages.
- Required versus optional fields.
- Unknown method and unknown field behavior.
- Maximum payload sizes.
- Request cancellation and connection-close semantics.
- Ordering guarantees for responses.

Protocol versions use an explicit major/minor scheme. Additive optional fields and methods may be introduced in a compatible minor version; existing field meaning and required behavior must not change within a major version.

The protocol schema and examples are maintained as source documentation in the repository and consumed by both server tests and extension tests where practical.

## 7. Runtime, session and connection lifecycle

The integration host is an independently controllable runtime service inside the running game process. Its lifecycle is distinct from the game lifecycle.

- The integration starts in the stopped state by default and is not started automatically with the game. The user can start, stop and restart it from Settings while playing; none of these operations may require a game restart.
- The application exposes explicit start, stop and restart operations. These operations are safe to invoke repeatedly: starting an already-running host and stopping an already-stopped host must have defined, idempotent behavior.
- Starting binds the loopback endpoint, creates fresh authentication credentials, publishes discovery data and makes the service available for client sessions.
- Stopping prevents new connections, closes the active client session, cancels in-flight connection-scoped requests/subscriptions, stops the listener and removes discovery data. The game itself continues running.
- Stopping or restarting the integration must not stop, pause, or otherwise alter scripts/processes that have already been launched through the game-owned process lifecycle. Their ownership remains with the game.
- Restarting is equivalent to a clean stop followed by a fresh start: old connections and credentials become invalid, and clients must rediscover and establish a new session.
- Application shutdown stops the integration if it is running and performs the same cleanup.
- The application must surface the integration's current state (at minimum stopped, starting, running and stopping, plus a failure state) so the in-game control can report meaningful feedback.

A connection represents one client session attached to one running integration instance.

- The server supports one active VS Code client session initially; additional clients are rejected with a clear busy response rather than silently sharing document/run state.
- The client initializes and negotiates protocol compatibility before issuing feature requests.
- The server reports game/session readiness and relevant capability information during initialization.
- Client disconnect cancels connection-scoped requests and subscriptions. It must not implicitly terminate a script process that has already been launched. The receive loop must remain responsive while application requests execute; requests are bounded per session (currently 32 concurrent requests) so disconnect can be detected and cancellation propagated.
- The extension reconnects with bounded backoff while the integration is expected to be available, re-reads discovery data after failure, and distinguishes game shutdown from temporary transport loss and an intentionally stopped integration.
- When the integration becomes available after being stopped, the extension can discover it and reconnect without requiring a game or VS Code restart.
- Reconnection creates a fresh session and refreshes workspace/document state; it must not replay stale requests.

The server must not hold game-owner-thread work while a client is disconnected.

## 8. Initial VS Code workflows

The first rewritten extension will support these workflows, subject to the detailed method contracts defined during implementation:

1. **Connect to the running game** — discover, authenticate, negotiate protocol and show connection state.
2. **Browse game files** — expose one `NullByte` virtual workspace root containing a folder for every server discovered by the player. Each server folder is labelled only with its hostname and exposes that server's script files, without exposing raw filesystem internals. The current server is identified by protocol metadata, not by changing its folder name.
3. **Open and edit scripts** — read files through Core file operations and save with optimistic concurrency checks so external changes are not silently overwritten.
4. **Language intelligence** — provide completion, hover, signature help, definition and diagnostics from NullByte's scripting language services. The extension publishes debounced diagnostics for open `.cx` documents and included files to VS Code's Problems panel, preserving source ranges, severity and diagnostic IDs. Results are correlated to the submitted document version so stale responses are discarded.
5. **Run scripts** — invoke the game-owned script process lifecycle, with explicit script path and arguments. The VS Code client provides a simple Run command that supplies no arguments and a separate Run with Arguments command that prompts for them. Unsaved content must be saved before execution. Return process identity and structured compilation/start errors. Running processes remain owned by the game and follow the existing process lifecycle rules.
6. **Connection feedback** — surface disconnected, incompatible, unauthorized, busy, integration-stopped and game-shutdown states clearly.

The extension does not compile or execute scripts locally. It does not implement a parallel parser or language semantic model. The agreed legacy feature-parity scope, quality requirements, explicit deferrals and packaging checklist are defined in §§13–15 of this specification.

## 9. File consistency and security

All file operations go through Core application operations and preserve existing server discovery, path normalization, working-directory rules and game-defined filesystem semantics.

Writes must carry an expected modification identity/timestamp (or an explicit create-only expectation). A conflict is returned as a structured error; the extension must offer reload/compare rather than silently overwriting another change.
All incoming paths are validated by the application layer. The protocol must not permit arbitrary host filesystem access. Authentication protects local clients from accidental/unauthorized access; it is not a substitute for validating every operation.

Script execution is subject to existing actor policy, RAM, capability, process ownership and game-state rules. The integration must not bypass these policies. Requests initiated by the external client use the `Integration` actor kind and are authorized explicitly under that identity. A script launched by such a request still runs as a `Script` actor; the initiating integration may be retained as process attribution, but must not replace the script's execution identity.

## 10. Testing and acceptance

### Protocol and host tests

- Contract serialization/deserialization and envelope validation.
- Version negotiation: compatible, unsupported major, and supported minor behavior.
- Authentication success/failure and loopback-only binding.
- Discovery creation, atomic replacement, stale cleanup, stop cleanup and application-shutdown cleanup.
- Start/stop/restart while application services and a game session remain active.
- Idempotent start/stop behavior and recovery from startup failure.
- Restart invalidates old endpoints/credentials and allows a fresh client session.
- Stopping the integration does not terminate or mutate already-running game script processes.
- Request correlation, structured errors, unknown methods and malformed messages.
- File-change event forwarding, notification serialization and session-scoped subscription cleanup.
- Disconnect, reconnect, shutdown and cancellation lifecycle.
- Payload/connection limits and invalid-path rejection.
- No WPF or Presentation dependency in protocol/host tests.

### Application integration tests

- File browse/read/write, create-only writes and optimistic concurrency conflicts.
- Completion, hover and diagnostics request/response mapping.
- Script run, compilation rejection, process identity and disconnect behavior.
- Ensure all stateful operations still pass through Core/Scripting ownership and policy.
- Integration-originated operations carry the `Integration` actor kind and are subject to explicit policies; launched scripts retain `Script` execution identity.

### Extension tests

- Discovery and connection state, including integration stopped/started while VS Code remains open.
- Protocol version mismatch and authentication failures.
- File provider, pushed file-change handling, directory refresh, document save/conflict behavior, directory creation, delete and rename/move.
- Language feature mapping and diagnostics.
- Run (no arguments) and Run with Arguments command handling.
- RAM-cost command and CodeLens behavior.
- Reconnect and game shutdown behavior.

### M11 acceptance

M11 is complete when the roadmap acceptance criteria are met, all agreed VS Code workflows above work end-to-end, protocol/runtime lifecycle behavior is automated-tested, the extension is a clean rewrite, and documentation describes setup, supported workflows, security and compatibility. In particular, a user must be able to start, stop and restart the integration during an active game session without restarting the game, and stopping it must not disrupt gameplay or already-running game processes.

## 11. Proposed repository layout

Exact names may be adjusted to match existing conventions during implementation.

```text
NullByte.Core/
  Integrations/
    Contracts/
    Sessions/
    ... application-facing integration use cases

NullByte.Infrastructure/
  Integrations/
    Hosting/
    Transport/
    Discovery/
    Serialization/

NullByte.Presentation/
  Integration/
    ... composition and runtime lifecycle control only

NullByte.vscode/
  src/
  test/
  package.json
  tsconfig.json
  README.md
```

Protocol and host tests remain in the owning .NET test projects. The standalone TypeScript extension keeps its tests under `NullByte.vscode/test` and is validated by its own GitHub Actions workflow.

## 12. Implementation sequence

- **M11.1 — Protocol and architecture:** finalize this specification, message schemas, runtime lifecycle and security decisions.
- **M11.2 — Host and protocol:** implement Core contracts, Infrastructure host/transport/discovery and automated .NET tests, including independently controllable start/stop/restart.
- **M11.3 — VS Code rewrite:** create the standalone TypeScript extension; implement discovery/authentication, connection status, reconnect after runtime start/stop/restart, virtual workspace files, optimistic-concurrency editing and the language features currently advertised by protocol capabilities, including protocol 1.2 diagnostics.
- **M11.4 — Execution workflow:** integrate run/arguments/process feedback and end-to-end behavior.
- **M11.5 — Documentation and final acceptance review:** reconcile implementation documentation, record automated coverage and deliberate deferrals, and complete the manual acceptance review.
- **M11.6 — Packaging and release validation:** produce the VSIX locally as a manual action, install it in VS Code and validate it against the corresponding game build. GitHub Actions must not package or upload VSIX files.

The VS Code rewrite is a clean implementation, not an optional migration path. M11.1–M11.6 are complete: implementation, documentation, automated verification, local VSIX packaging/installation and manual end-to-end acceptance against the running game have passed. The VSIX is an internal installable package; publication remains a separate decision and is not implied by M11 completion.

## 13. Agreed legacy feature-parity scope

This section consolidates the feature-gap assessment against the legacy `Version0_8` extension. The old implementation is a behavioural and UX reference only; its source, dependencies and protocol are not carried forward. This is the single source of truth for the agreed extension scope and replaces the former standalone gap-analysis document.

### 13.1 Complete virtual filesystem operations

**Decision: expose all filesystem operations supported by the game.** In addition to listing, reading and writing, the extension must support:

- [x] Create directory.
- [x] Delete file.
- [x] Delete directory, following the game's recursive/non-recursive semantics.
- [x] Rename or move file.
- [x] Rename or move directory.

Operations must use documented protocol methods and Core application use cases, preserve server identity and virtual-path rules, validate permissions and paths on the application side, and surface collisions, missing paths and non-empty-directory failures as actionable errors. File-change notifications must keep Explorer state consistent. Define safe behavior for open or dirty documents affected by deletion or rename. Add protocol, application and extension tests for success, failure, validation and notifications.

### 13.2 RAM-cost analysis

**Decision: add the legacy RAM-cost tooling.**

- [x] Add a command to calculate and display the RAM cost of the current script.
- [x] Add an editor CodeLens affordance for RAM-cost analysis.
- [x] Use the game's existing compiler/RAM-analysis service; do not duplicate compilation or analysis in TypeScript.
- [x] Analyze the current editor buffer, including unsaved edits, and preserve include-resolution behavior.
- [x] Present analysis failures clearly and keep RAM analysis distinct from script execution.

### 13.3 Script execution commands

**Decision: provide two separate commands.**

- [x] **Run** — execute the current script with an empty argument list and never prompt for arguments.
- [x] **Run with Arguments** — prompt for arguments, then execute the current script with those arguments.
- [x] Provide a convenient editor CodeLens/run affordance where appropriate; it must not force an argument prompt for simple Run.
- [x] Save the current document before either command. If saving fails or a concurrency conflict exists, do not execute stale content.
- [x] Submit execution through the game's process lifecycle. The extension must not compile or execute scripts locally.
- [x] Surface process identity and structured compilation/start errors.
- [x] Preserve process ownership: disconnecting or stopping the integration must not terminate an already-launched game process.
- [x] Test command-line argument parsing for empty input, whitespace, quoted/space-containing values, escaped quotes and malformed quoting; test game-side process dispatch and protocol authorization.
- [ ] Manual acceptance: verify save-conflict handling, invalid-script feedback and that a launched process continues after VS Code disconnects or the integration is stopped.

### 13.4 Language mode and grammar

**Decision: retain the current approach for now.** The extension continues assigning `.cx` documents to VS Code's `csharp` language mode. A dedicated NullByte language ID, TextMate grammar and custom language configuration are deferred. Revisit only if testing demonstrates concrete limitations that cannot be addressed through C# language mode and the existing providers.

### 13.5 Connection discovery configuration

**Decision: retain the game-managed discovery file.** A configurable discovery-file location or manually configured endpoint is not required for this release. Loopback-only binding and per-start credentials remain mandatory. Revisit only if a real deployment or development scenario demonstrates that managed discovery is insufficient.

## 14. Quality, regression and acceptance coverage

The following work is part of completing the agreed feature set:

- [x] Gate the NullByte root filesystem listing on the integration controller's connected state. The Extension Host regression test verifies that an Explorer enumeration arriving during extension-host recovery waits and sends exactly one successful `servers.list` request after reconnection; a stopped controller and a connection timeout fail cleanly.
- [x] Add a VS Code Extension Host test harness and initial filesystem-provider regression tests for shared-root/multi-server mapping, file reads and optimistic-concurrency writes, directory creation/listing, nested directory rename, recursive deletion, cross-server move rejection and file-change notifications. Run these tests on Windows in CI.
- [x] Extend filesystem-provider regression tests for legacy URI layouts, root and missing-path guards, create-only writes, destination collisions, non-recursive deletion rejection, stale-write conflicts and notification-driven metadata invalidation. Run the Extension Host suite on Windows and Ubuntu in CI.
- [x] Add Extension Host regression tests for completion, hover, signature help and go-to-definition, including protocol request context, completion edits/kind/RAM detail, hover markdown, active-parameter bounds, multi-server definition URI/position mapping, and safe no-result behavior when the server mapping or connection is unavailable.
- [ ] Deferred: add broader automated coverage for RAM CodeLens cache invalidation/refresh and full script-run command behavior. Current feature tests and manual play-testing provide coverage for shipped behavior; this is not a release blocker for this local integration.
- [x] Add diagnostics regression coverage for protocol severity and 1-based range conversion, aggregation/deduplication across open-script results, and stale-response rejection after generation/version changes, document closure or client replacement.
- [x] Add diagnostics-controller Extension Host lifecycle coverage for included-file change refresh, clearing on disconnect, fresh-client republishing after reconnect, and removal when the final open script closes.
- [x] Complete manual end-to-end acceptance using the locally packaged and installed VSIX against the running game. This validates the real extension/game integration without adding a broad, environment-dependent end-to-end harness to CI.
- [x] Add host regression tests for cancellation of an in-flight application request after client disconnect, draining incomplete handshakes before stop completes, rejecting non-loopback Origin headers, accepting loopback origins and rejecting credentials from before restart.
- [x] Add host tests for stale discovery replacement after exclusive-lock acquisition and owner-only Unix discovery directory/document/lock permissions.
- [x] Cover proportionate host lifecycle/security risks: start/stop/restart, stale discovery replacement, authentication invalidation, disconnect cancellation, shutdown draining, loopback Origin validation and Unix discovery permissions. Further malformed-request and saturation stress suites are deliberately deferred as disproportionate for the loopback-only, single-client integration.
- [x] Verify protocol version negotiation and capability advertisement for the implemented protocol 1.0–1.3 method surface through protocol and host tests.
- [x] Update setup documentation and the codebase/roadmap maps as implementation evolves.
- [x] Compare the completed extension against legacy workflows and record remaining intentional differences in §§13.4–13.5.

Diagnostics are implemented in the rewritten extension, with mapping, aggregation, stale-response and controller lifecycle regression tests. The remaining deferred tests above are not required to duplicate the feature implementation. The extension continues to use C# language mode and game-managed discovery as the accepted initial-release choices.

## 14.1 Manual acceptance record

The following checks were performed against the running game and the locally installed VSIX. The manual end-to-end acceptance passed:

- [x] Confirm extension activation is passive: opening VS Code or installing the extension does not start discovery; **NullByte: Connect** and the game-initiated `vscode://nullbyte.nullbyte-vscode/launch` URI do.
- [x] Confirm the first successful manual connection replaces the active workspace with the single NullByte workspace, and reconnecting does not replace it again.
- [x] Verify that an explicit Connect request survives workspace replacement/extension-host restart, resumes automatically in the restored NullByte workspace, and successfully discovers all game servers. The persistent diagnostic log confirms the reconnect sequence; initial Explorer enumeration waits for that connection.
- [x] Start the integration from Settings while a game is already running; connect VS Code without restarting either application.
- [x] Stop and restart the integration while VS Code remains open; verify automatic rediscovery/reconnection and workspace refresh.
- [x] Edit and save a `.cx` file; verify file synchronization and optimistic-concurrency conflict handling.
- [x] Verify completion, hover, signature help, definition and diagnostics on real game scripts, including included-file diagnostics.
- [x] Verify automatic RAM CodeLens updates and inspect the RAM breakdown.
- [x] Verify both Run CodeLens actions, argument parsing, save-before-run behavior and process feedback.
- [x] Launch a script, then stop/restart the integration; verify the already-launched game process continues independently.

## 15. Final packaging and release validation

Packaging is the final M11 step, after implementation, tests and acceptance review. The initial package version remains `0.1.0` with VS Code engine compatibility `^1.96.0`; the versioning and protocol compatibility policy is defined below. The package is an internal validation artifact, not a publication decision.

- [x] Define and document the initial package version and compatibility policy. The first internal package remains `0.1.0`; subsequent extension releases follow Semantic Versioning (patch for fixes, minor for backward-compatible features, major for breaking extension changes). This build targets the `nullbyte.external` protocol 1.3 method surface; major protocol mismatches remain incompatible and optional method availability is capability-checked. The package version is not a Marketplace publication or licensing decision.
- [x] Produce a reproducible VS Code extension package (`.vsix`) from the standalone TypeScript project. From `NullByte.vscode/`, run `npm ci`, `npm test`, then `npm run package` locally when you intentionally want to create an installable package. Packaging uses the pinned `@vscode/vsce` 4.1.1 tool and Node.js 22; `vsce package` runs the `vscode:prepublish` compile.
- [x] Configure package exclusions for `test/**`, source files, editor/test configuration, lockfiles, source maps and generated development files. The VS Code extension alone is licensed under MIT, with its license text in `NullByte.vscode/LICENSE` and `"license": "MIT"` in its manifest. This does not license the game or the rest of the repository. Inspect the locally generated VSIX contents during manual packaging validation.
- [x] Produce, install and validate the local `.vsix`; the manual acceptance record in §14.1 confirms the extension/game workflows passed against the running game.
- [ ] Deferred release follow-up: verify upgrade/reinstall behavior and compatibility/error messaging when the game protocol version is unsupported. These checks are not blockers for the completed M11 implementation; perform them before a broader extension release if applicable.
- [ ] Publish the `.vsix` and associated release artifacts through the agreed release channel only after review and explicit release approval; packaging does not itself authorize publication.
- [x] Keep VSIX creation as a local, manual action. GitHub Actions validates source and tests only; it must not build, upload or publish VSIX packages.

**M11 completion criteria have been met:** the locally installable VSIX was tested end-to-end against the running game, both CI workflows passed, and setup/implementation documentation was updated. Publication and any additional upgrade/reinstall compatibility checks remain separate release decisions.
