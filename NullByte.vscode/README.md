# NullByte for Visual Studio Code

A clean TypeScript implementation of the NullByte external-editor client. It connects to a running game through the versioned, loopback-only `nullbyte.external` WebSocket protocol. The extension does not compile or execute scripts itself.

## Development

Requirements: Node.js 20+, npm and Visual Studio Code 1.96+. Packaging the VSIX requires Node.js 22+.

```powershell
cd NullByte.vscode
npm install
npm test
npm run compile
code .
```

To create an installable VSIX from a clean dependency install (Node.js 22+):

```powershell
npm ci
npm test
npm run package
```

The command uses the pinned `@vscode/vsce` 4.1.1 tool and runs the extension prepublish compile. It creates `nullbyte.nullbyte-vscode-0.1.0.vsix` in this directory. VSIX creation is intentionally a local, manual action; GitHub Actions does not package or upload releases.

Press F5 to launch an Extension Development Host after opening this folder in VS Code.

### Automated tests

- `npm test` runs the fast Node.js unit tests.
- `npm run test:vscode` launches a clean VS Code Extension Host and runs filesystem, language-provider and diagnostics regression tests against deterministic fake game clients. Coverage includes multi-server path mapping, file mutations/conflicts/notifications, completion, hover, signature help, go-to-definition, diagnostic severity/range mapping, aggregation/deduplication and stale-response guards. It downloads the pinned `@vscode/test-electron` runner on demand and uses the stable VS Code build.

The GitHub Actions workflow runs both test layers and compiles the extension on Windows. It does not create or upload VSIX packages. Build a package locally with `npm run package`, then install that local VSIX into a clean VS Code profile for the manual release checks.

## Connection lifecycle

The extension is passive when VS Code starts in an unrelated workspace: it does not poll for the game or attempt a connection automatically. Use **NullByte: Connect** or click the NullByte status-bar item to begin discovery. The game's **Launch VS Code** button opens `vscode://nullbyte.nullbyte-vscode/launch`, which this extension handles as an explicit connect request in the current window. An explicit connection request is persisted in VS Code global state. If replacing the workspace restarts the extension host, the extension resumes that requested connection when the restored workspace is the NullByte root. The intent is cleared by **NullByte: Disconnect**; it is not inferred merely from the presence of the extension or a NullByte workspace. It then checks the current user's local application-data discovery file (`%LOCALAPPDATA%\\NullByte\\integration.json` on Windows), reads the current endpoint and per-start bearer token, authenticates the WebSocket handshake and negotiates protocol version 1.3. If the game stops or restarts its integration host, the extension reconnects with bounded backoff while that manually started connection session remains active. **NullByte: Disconnect** stops discovery and reconnection.

The token is never written to the output channel. The extension does not accept a manually supplied remote endpoint.

## In-game integration controls

The integration host is stopped by default. In the running NullByte game, open **Settings → External editor integration** and use **Start**, **Stop** or **Restart**. Once it is running, **Launch VS Code** connects the current VS Code window to the game and opens the NullByte workspace. The status text reports the current state and, while running, the loopback endpoint. Starting or restarting publishes a fresh discovery document and bearer credential; VS Code discovers these automatically. Stopping the integration disconnects the editor but does not stop the game or scripts that have already been launched. The game process does not need to restart when the integration is toggled.

## Commands

- **NullByte: Connect** — manually begin discovery and connection attempts. On the first successful connection, the current VS Code workspace is replaced with the NullByte workspace.
- **NullByte: Disconnect** — clear the persisted connection intent and stop this extension's connection attempts.
- **NullByte: Open Workspace** — replace the current VS Code workspace with the shared NullByte virtual workspace containing all discovered servers.
- **NullByte: Show Output** — open the NullByte output channel.
- **NullByte: Open Diagnostic Log** — open the persistent diagnostic log. Unlike the Output channel, this file survives workspace replacement and extension-host restarts. It is stored in the extension's VS Code global storage and automatically bounded to approximately 2 MiB.
- **NullByte: Calculate RAM Cost** — analyze the active `.cx` script buffer, including unsaved edits and included files, and display its static RAM requirement. Each game script also displays its calculated cost automatically in a CodeLens (`RAM: xx.xx GB`). It recalculates after edits and changes to other open or included files, with a short debounce and per-document-version caching. While analysis is running it displays `RAM: Calculating…`; scripts that cannot be analyzed display `RAM: Unavailable`. Selecting the CodeLens opens the component breakdown.
- **NullByte: Run Script** — save the active `.cx` file and start it on the server that contains the file. The command is also bound to `Ctrl+F5`.
- **NullByte: Run Script with Arguments** — prompt for a command-line-style argument string (quoted values may contain spaces), save the file, and start it with the parsed argument list. Both commands report the game process ID and compilation/start errors. Each `.cx` script also shows **Run** and **Run with Arguments** CodeLens actions at the top of the file, alongside its automatic RAM-cost CodeLens.

## Current support

- Workspace discovery and connection status.
- One **NullByte** workspace root containing a folder for every server discovered by the player. Server folders display only their hostname and contain that server's virtual files.
- File editing with optimistic-concurrency saves and game-pushed create/change/delete notifications.
- Create directories, delete files and directories (with explicit recursive behavior), and rename/move files or directories within one server. Rename never overwrites an existing destination, even when VS Code requests overwrite.
- `.cx` game scripts are automatically assigned VS Code's `csharp` language mode, enabling C# syntax highlighting and the extension's language features when the C# language support is installed.
- C# completion, hover, signature help, go-to-definition and compiler/analyzer diagnostics through the game's language service.
- Live diagnostics for open `.cx` files, including included files, shown in VS Code's Problems panel with source ranges, severity and diagnostic IDs.
- Static RAM-cost analysis using the game's compiler and Script API cost annotations, with a per-component breakdown and compiler/analyzer errors when analysis cannot complete.

The agreed feature-parity scope, automated coverage, deliberate deferrals and packaging requirements are consolidated in the repository-root `M11_SPECIFICATION.md`, §§13–15. M11 remains open until the VSIX is packaged and clean-profile installation is validated against the corresponding game build. The extension will continue using C# language mode for `.cx` files and the game-managed discovery file for now.

## Security and boundaries

The extension only uses the discovery document published by the local game. It does not expose a configurable network endpoint, write to arbitrary host paths, or run a local script compiler. Game file operations and language services remain owned by NullByte.

## License

The VS Code extension in this directory is licensed under the MIT License; see [LICENSE](LICENSE). This license applies to the extension only and does not grant rights to the NullByte game or other repository contents.
