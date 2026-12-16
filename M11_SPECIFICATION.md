# M11 — External Integrations Specification

**Status:** Draft for review  
**Target milestone:** M11  
**Implementation branch:** `feature/m11-external-integrations`

## 1. Purpose

M11 introduces a supported application-level integration boundary so external development tools can work with a running NullByte game without depending on the WPF presentation layer.

The first client is a **new VS Code extension implementation**. The existing extension is reference material only: its workflows and useful UX may be reviewed, but its source, dependencies, and protocol assumptions are not carried forward.

The integration is intended to be reusable by future external tools. It is not a general-purpose remote-control API and is not exposed beyond the local machine.

## 2. Goals

- Define a documented, versioned JSON protocol over WebSocket.
- Keep protocol contracts independent of WPF and mutable Domain state.
- Host the integration in the application process, with transport and runtime adapters outside Core.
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
- **NullByte.Infrastructure:** hosts the loopback WebSocket endpoint, handles JSON serialization, authentication, connection lifecycle and adapts protocol requests to Core contracts.
- **NullByte.Scripting:** remains responsible for compilation, language intelligence, script execution and process lifecycle. It exposes these through existing or newly defined application-facing adapters; it does not know about WebSocket or VS Code.
- **NullByte.Presentation:** composes and starts/stops the integration host with the application lifecycle. It does not own protocol behavior or expose presentation types.
- **VS Code extension:** owns VS Code commands, editor integration, document synchronization, language-client UX, diagnostics presentation and connection/reconnection UX.

No mutable Domain object crosses the integration boundary. All data crossing it is an explicit immutable DTO or protocol value.

## 5. Transport and local discovery

### 5.1 Transport

Use WebSocket with UTF-8 JSON messages. The server binds only to the loopback interface and chooses an available ephemeral port. The protocol is message-oriented; each JSON message is one complete protocol envelope.

The transport implementation must enforce configurable message-size and connection limits. Malformed JSON, invalid envelopes and unsupported protocol versions must fail safely without terminating the game.

### 5.2 Discovery and authentication

The game publishes a local discovery document in the current user's local application-data directory. It contains:

- Protocol identifier and supported protocol version.
- Loopback WebSocket URI and selected port.
- A cryptographically random per-process bearer credential.
- Game instance identifier and process start identity, sufficient to detect stale discovery data.

The discovery document must be created atomically, protected with current-user-only filesystem permissions where supported, and removed on orderly shutdown. Startup must safely replace stale data only after validating that it does not belong to a live instance.

The extension reads this document to connect. The credential is sent as part of the WebSocket authentication handshake and must never be logged. The server rejects unauthenticated clients before accepting protocol requests. The listener must reject non-loopback origins/addresses and must not accept connections from remote interfaces.

The exact discovery filename/location and handshake mechanism will be fixed in the implementation design, with security tests covering stale files, invalid credentials and non-loopback binding.

## 6. Protocol envelope and versioning

Every client request uses a versioned envelope with:

- Protocol version.
- Request identifier unique within the connection.
- Method name.
- Method-specific parameters.

Every response echoes the request identifier and contains either a result or a structured error. Server-initiated notifications have a notification method and parameters but no request identifier.

The protocol must define:
- Stable error codes and human-readable messages.
- Required versus optional fields.
- Unknown method and unknown field behavior.
- Maximum payload sizes.
- Request cancellation and connection-close semantics.
- Ordering guarantees for notifications and responses.

Protocol versions use an explicit major/minor scheme. A connection begins with a version negotiation/initialization exchange. A major-version mismatch is rejected with a structured compatibility error. Additive optional fields and methods may be introduced in a compatible minor version; existing field meaning and required behavior must not change within a major version.

The protocol schema and examples are maintained as source documentation in the repository and consumed by both server tests and extension tests where practical.

## 7. Session and lifecycle

A connection represents one client session attached to one running game instance.

- The server supports one active VS Code client session initially; additional clients are rejected with a clear busy response rather than silently sharing document/run state.
- The client initializes and negotiates protocol compatibility before issuing feature requests.
- The server reports game/session readiness and relevant capability information during initialization.
- Game shutdown closes active sessions and removes discovery data.
- Client disconnect cancels connection-scoped requests and subscriptions. It must not implicitly terminate a script process that has already been launched.
- The extension reconnects with bounded backoff, re-reads discovery data after failure, and distinguishes game shutdown from temporary transport loss.
- Reconnection creates a fresh session and refreshes workspace/document state; it must not replay stale requests.

The server must not hold game-owner-thread work while a client is disconnected.

## 8. Initial VS Code workflows

The first rewritten extension will support these workflows, subject to the detailed method contracts defined during implementation:

1. **Connect to the running game** — discover, authenticate, negotiate protocol and show connection state.
2. **Browse game files** — expose the connected/discovered server's script files as a VS Code workspace/tree, without exposing raw filesystem internals.
3. **Open and edit scripts** — read files through Core file operations and save with optimistic concurrency checks so external changes are not silently overwritten.
4. **Language intelligence** — provide completion and hover information from NullByte's scripting language services. Diagnostics are published to VS Code with source locations and severity. Additional language features are included only where the existing language service supports them cleanly.
5. **Run scripts** — invoke the game-owned script process lifecycle, with explicit script path and arguments. Unsaved content must be saved before execution. Return process identity and structured compilation/start errors. Running processes remain owned by the game and follow the existing process lifecycle rules.
6. **Connection feedback** — surface disconnected, incompatible, unauthorized, busy and game-shutdown states clearly.

The extension does not compile or execute scripts locally. It does not implement a parallel parser or language semantic model.

## 9. File consistency and security

File reads and writes go through Core application operations and preserve existing server discovery, path normalization and working-directory rules.

Writes must carry an expected modification identity/timestamp (or an explicit create-only expectation). A conflict is returned as a structured error; the extension must offer reload/compare rather than silently overwriting another change.

All incoming paths are validated by the application layer. The protocol must not permit arbitrary host filesystem access. Authentication protects local clients from accidental/unauthorized access; it is not a substitute for validating every operation.

Script execution is subject to existing actor policy, RAM, capability, process ownership and game-state rules. The integration must not bypass these policies.

## 10. Testing and acceptance

### Protocol and host tests

- Contract serialization/deserialization and envelope validation.
- Version negotiation: compatible, unsupported major, and supported minor behavior.
- Authentication success/failure and loopback-only binding.
- Discovery creation, atomic replacement, stale cleanup and shutdown cleanup.
- Request correlation, structured errors, unknown methods and malformed messages.
- Disconnect, reconnect, shutdown and cancellation lifecycle.
- Payload/connection limits and invalid-path rejection.
- No WPF or Presentation dependency in protocol/host tests.

### Application integration tests

- File browse/read/write, create-only writes and optimistic concurrency conflicts.
- Completion, hover and diagnostics request/response mapping.
- Script run, compilation rejection, process identity and disconnect behavior.
- Ensure all stateful operations still pass through Core/Scripting ownership and policy.

### Extension tests

- Discovery and connection state.
- Protocol version mismatch and authentication failures.
- File provider and document save/conflict behavior.
- Language feature mapping and diagnostics.
- Run command and argument handling.
- Reconnect and game shutdown behavior.

### M11 acceptance

M11 is complete when the roadmap acceptance criteria are met, all agreed VS Code workflows above work end-to-end, protocol/lifecycle behavior is automated-tested, the extension is a clean rewrite, and documentation describes setup, supported workflows, security and compatibility.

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
    ... composition and application lifecycle only

NullByte.vscode/
  src/
  test/
  package.json
  tsconfig.json
  README.md
```

Tests remain in the owning .NET test projects, with a dedicated extension test suite under `NullByte.vscode/test`.

## 12. Implementation sequence

- **M11.1 — Protocol and architecture:** finalize this specification, message schemas, lifecycle and security decisions.
- **M11.2 — Host and protocol:** implement Core contracts, Infrastructure host/transport/discovery and automated .NET tests.
- **M11.3 — VS Code rewrite:** create the extension project and implement connection, file provider, editing, language features and diagnostics.
- **M11.4 — Execution workflow:** integrate run/arguments/process feedback and end-to-end behavior.
- **M11.5 — Hardening and documentation:** lifecycle/security testing, architecture review, developer setup and milestone acceptance.

The VS Code rewrite is part of the planned work, not an optional migration path.
