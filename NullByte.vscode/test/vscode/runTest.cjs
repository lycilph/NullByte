const assert = require("node:assert/strict");
const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const vscode = require("vscode");
const { GameFileSystemProvider } = require("../../out/filesystem");
const { ProtocolError } = require("../../out/protocol");

class FakeGame {
  constructor() {
    this.revision = 0;
    this.servers = [
      { serverId: "home-id", hostname: "home", isCurrent: true },
      { serverId: "ironworks-id", hostname: "ironworks", isCurrent: false },
    ];
    this.directories = new Map([
      ["home-id", new Set([""])],
      ["ironworks-id", new Set([""])],
    ]);
    this.files = new Map([
      ["home-id", new Map([["main.cx", this.file("home script")]])],
      ["ironworks-id", new Map([["test.cx", this.file("ironworks script")]])],
    ]);
    this.requests = [];
    this.client = { isOpen: true, request: (method, params) => this.request(method, params) };
    this.provider = new GameFileSystemProvider({ activeClient: this.client }, () => undefined);
  }

  file(content) {
    return { content, modifiedAt: new Date(Date.UTC(2026, 0, 1, 0, 0, this.revision++)).toISOString() };
  }

  async initialize() {
    await this.provider.readDirectory(vscode.Uri.from({ scheme: "nullbyte", path: "/" }));
  }

  async request(method, params) {
    this.requests.push({ method, params });
    if (method === "servers.list") return { servers: this.servers };
    const directories = this.directories.get(params.serverId);
    const files = this.files.get(params.serverId);
    if (!directories || !files) throw new ProtocolError("server-not-found", "Unknown server.");

    switch (method) {
      case "files.list": {
        const directory = normalize(params.directory);
        if (!directories.has(directory)) throw new ProtocolError("directory-not-found", "Directory not found.");
        const prefix = directory ? directory + "/" : "";
        const names = new Map();
        for (const candidate of directories) {
          if (!candidate.startsWith(prefix) || candidate === directory) continue;
          const name = candidate.slice(prefix.length);
          if (name && !name.includes("/")) names.set(name, true);
        }
        for (const candidate of files.keys()) {
          if (!candidate.startsWith(prefix)) continue;
          const name = candidate.slice(prefix.length);
          if (name && !name.includes("/")) names.set(name, false);
        }
        return { serverId: params.serverId, directory, entries: [...names].map(([name, isDirectory]) => ({ name, isDirectory })) };
      }
      case "files.read": {
        const file = files.get(normalize(params.path));
        if (!file) throw new ProtocolError("file-not-found", "File not found.");
        return { serverId: params.serverId, hostname: hostname(this.servers, params.serverId), path: params.path, ...file };
      }
      case "files.write": {
        const target = normalize(params.path);
        const existing = files.get(target);
        if (params.mustNotExist && existing) throw new ProtocolError("file-already-exists", "File exists.");
        if (!params.mustNotExist && (!existing || existing.modifiedAt !== params.expectedModifiedAt)) {
          throw new ProtocolError("file-changed", "File changed.");
        }
        if (!directories.has(parent(target))) throw new ProtocolError("directory-not-found", "Directory not found.");
        const file = this.file(params.content);
        files.set(target, file);
        return { serverId: params.serverId, hostname: hostname(this.servers, params.serverId), path: target, ...file };
      }
      case "files.createDirectory": {
        const target = normalize(params.path);
        if (directories.has(target) || files.has(target)) throw new ProtocolError("directory-already-exists", "Path exists.");
        if (!directories.has(parent(target))) throw new ProtocolError("directory-not-found", "Parent not found.");
        directories.add(target);
        return {};
      }
      case "files.delete": {
        const target = normalize(params.path);
        if (files.has(target)) { files.delete(target); return {}; }
        if (!target || !directories.has(target)) throw new ProtocolError("file-not-found", "Path not found.");
        const prefix = target + "/";
        const nestedFiles = [...files.keys()].filter(value => value.startsWith(prefix));
        const nestedDirs = [...directories].filter(value => value.startsWith(prefix));
        if (!params.recursive && (nestedFiles.length || nestedDirs.length)) {
          throw new ProtocolError("directory-not-empty", "Directory not empty.");
        }
        for (const value of nestedFiles) files.delete(value);
        for (const value of nestedDirs) directories.delete(value);
        directories.delete(target);
        return {};
      }
      case "files.rename": {
        const source = normalize(params.path);
        const target = normalize(params.destinationPath);
        if (files.has(target) || directories.has(target)) throw new ProtocolError("destination-already-exists", "Destination exists.");
        if (!directories.has(parent(target))) throw new ProtocolError("directory-not-found", "Destination parent not found.");
        if (files.has(source)) {
          const value = files.get(source);
          files.delete(source);
          files.set(target, value);
          return {};
        }
        if (!source || !directories.has(source)) throw new ProtocolError("file-not-found", "Source not found.");
        const prefix = source + "/";
        for (const value of [...directories]) {
          if (value === source || value.startsWith(prefix)) {
            directories.add(target + value.slice(source.length));
            directories.delete(value);
          }
        }
        for (const [value, file] of [...files]) {
          if (value.startsWith(prefix)) {
            files.set(target + value.slice(source.length), file);
            files.delete(value);
          }
        }
        directories.delete(source);
        return {};
      }
      default: throw new Error("Unexpected fake protocol method: " + method);
    }
  }
}

function normalize(value) { return String(value || "").replace(/^\/+|\/+$/g, ""); }
function parent(value) { const index = value.lastIndexOf("/"); return index < 0 ? "" : value.slice(0, index); }
function hostname(servers, id) { return servers.find(server => server.serverId === id)?.hostname || "unknown"; }
function uri(path) { return vscode.Uri.from({ scheme: "nullbyte", path }); }

exports.run = async function run() {
  const game = new FakeGame();

  // Connecting to NullByte replaces the active workspace rather than adding
  // another folder to an unrelated project.
  const workspaceA = fs.mkdtempSync(path.join(os.tmpdir(), "nullbyte-workspace-a-"));
  const workspaceB = fs.mkdtempSync(path.join(os.tmpdir(), "nullbyte-workspace-b-"));
  const waitForWorkspaceChange = (operation) => new Promise((resolve, reject) => {
    const timeout = setTimeout(() => {
      subscription.dispose();
      reject(new Error(`Timed out waiting for workspace folder change: ${operation}`));
    }, 10000);
    const subscription = vscode.workspace.onDidChangeWorkspaceFolders(event => {
      clearTimeout(timeout);
      subscription.dispose();
      resolve(event);
    });
  });
  console.log("Extension Host test: preparing an existing multi-folder workspace.");
  const initialFolderCount = vscode.workspace.workspaceFolders?.length ?? 0;
  const initialWorkspaceChange = waitForWorkspaceChange("initial multi-folder setup");
  assert.equal(vscode.workspace.updateWorkspaceFolders(
    0,
    initialFolderCount,
    { uri: vscode.Uri.file(workspaceA), name: "Existing Project" },
    { uri: vscode.Uri.file(workspaceB), name: "Another Project" },
  ), true);
  await initialWorkspaceChange;
  console.log("Extension Host test: existing multi-folder workspace is ready.");

  console.log("Extension Host test: replacing workspace with NullByte.");
  await game.provider.ensureWorkspaceFolder();
  console.log("Extension Host test: NullByte workspace replacement completed.");
  assert.equal(vscode.workspace.workspaceFolders?.length, 1);
  assert.equal(vscode.workspace.workspaceFolders[0].uri.toString(), uri("/").toString());
  assert.equal(vscode.workspace.workspaceFolders[0].name, "NullByte");

  // Re-opening the workspace is idempotent and does not add duplicate folders.
  await game.provider.ensureWorkspaceFolder();
  assert.equal(vscode.workspace.workspaceFolders?.length, 1);
  fs.rmSync(workspaceA, { recursive: true, force: true });
  fs.rmSync(workspaceB, { recursive: true, force: true });

  console.log("Extension Host test: starting filesystem and language-provider regression checks.");
  await game.initialize();

  const root = await game.provider.readDirectory(uri("/"));
  assert.deepEqual(root.map(item => item[0]).sort(), ["home", "ironworks"]);
  assert.equal(game.provider.getServerId(uri("/ironworks")), "ironworks-id");
  assert.equal(game.provider.getGamePath(uri("/ironworks/test.cx")), "test.cx");
  assert.equal(game.provider.getServerId(vscode.Uri.from({
    scheme: "nullbyte", authority: "home-id", path: "/main.cx",
  })), "home-id");
  assert.equal(game.provider.getGamePath(uri("/NullByte/ironworks/test.cx")), "test.cx");

  await assert.rejects(
    () => game.provider.createDirectory(uri("/")),
    error => error instanceof vscode.FileSystemError && error.code === "NoPermissions",
  );
  await assert.rejects(
    () => game.provider.readDirectory(uri("/home/missing")),
    error => error instanceof vscode.FileSystemError && error.code === "FileNotFound",
  );

  const file = uri("/home/main.cx");
  assert.equal(Buffer.from(await game.provider.readFile(file)).toString("utf8"), "home script");
  await game.provider.writeFile(file, Buffer.from("updated"), { create: false, overwrite: true });
  assert.equal(Buffer.from(await game.provider.readFile(file)).toString("utf8"), "updated");

  const newFile = uri("/home/new.cx");
  await game.provider.writeFile(newFile, Buffer.from("created"), { create: true, overwrite: false });
  await assert.rejects(
    () => game.provider.writeFile(newFile, Buffer.from("duplicate"), { create: true, overwrite: false }),
    error => error instanceof vscode.FileSystemError && error.code === "FileExists",
  );
  await assert.rejects(
    () => game.provider.writeFile(uri("/home/absent.cx"), Buffer.from("missing"), { create: false, overwrite: true }),
    error => error instanceof vscode.FileSystemError && error.code === "FileNotFound",
  );

  await game.provider.createDirectory(uri("/home/projects"));
  await assert.rejects(
    () => game.provider.createDirectory(uri("/home/projects")),
    error => error instanceof vscode.FileSystemError && error.code === "FileExists",
  );
  const homeEntries = await game.provider.readDirectory(uri("/home"));
  assert.ok(homeEntries.some(([name, type]) => name === "projects" && type === vscode.FileType.Directory));

  await game.provider.createDirectory(uri("/home/projects/nested"));
  await game.provider.writeFile(uri("/home/projects/nested/file.cx"), Buffer.from("nested"), { create: true, overwrite: false });
  await assert.rejects(
    () => game.provider.delete(uri("/home/projects"), { recursive: false }),
    error => error instanceof vscode.FileSystemError && error.code === "NoPermissions",
  );
  await game.provider.rename(uri("/home/projects"), uri("/home/renamed"), { overwrite: false });
  assert.equal(Buffer.from(await game.provider.readFile(uri("/home/renamed/nested/file.cx"))).toString("utf8"), "nested");
  await assert.rejects(
    () => game.provider.rename(uri("/home/renamed/nested/file.cx"), uri("/home/main.cx"), { overwrite: true }),
    error => error instanceof vscode.FileSystemError && error.code === "FileExists",
  );
  assert.equal(Buffer.from(await game.provider.readFile(uri("/home/renamed/nested/file.cx"))).toString("utf8"), "nested");

  await assert.rejects(
    () => game.provider.rename(uri("/home/renamed/nested/file.cx"), uri("/ironworks/cross-server.cx"), { overwrite: false }),
    error => error instanceof vscode.FileSystemError && error.code === "Unavailable",
  );

  const events = [];
  const subscription = game.provider.onDidChangeFile(changes => events.push(...changes));
  game.provider.handleNotification("files.changed", {
    serverId: "home-id", path: "main.cx", kind: "changed", isDirectory: false,
  });
  subscription.dispose();
  assert.ok(events.some(event => event.uri.toString() === file.toString()));
  assert.ok(events.some(event => event.uri.toString() === uri("/home").toString()));

  // A notification must invalidate cached metadata so stat/read observes external edits.
  const beforeExternalChange = await game.provider.stat(newFile);
  const externalFile = game.file("changed outside VS Code");
  game.files.get("home-id").set("new.cx", externalFile);

  // A stale editor write is rejected rather than silently replacing the external edit.
  await assert.rejects(
    () => game.provider.writeFile(newFile, Buffer.from("stale editor buffer"), { create: false, overwrite: true }),
    error => error instanceof vscode.FileSystemError && error.code === "Unavailable",
  );
  game.provider.handleNotification("files.changed", {
    serverId: "home-id", path: "new.cx", kind: "changed", isDirectory: false,
  });
  const afterExternalChange = await game.provider.stat(newFile);
  assert.notEqual(afterExternalChange.size, beforeExternalChange.size);
  assert.equal(Buffer.from(await game.provider.readFile(newFile)).toString("utf8"), "changed outside VS Code");

  await game.provider.writeFile(newFile, Buffer.from("reloaded and saved"), { create: false, overwrite: true });
  assert.equal(Buffer.from(await game.provider.readFile(newFile)).toString("utf8"), "reloaded and saved");

  await game.provider.delete(uri("/home/renamed"), { recursive: true });
  await assert.rejects(
    () => game.provider.readDirectory(uri("/home/renamed")),
    error => error instanceof vscode.FileSystemError,
  );

  // Exercise the language-provider implementations with real VS Code value objects.
  const { createLanguageProviders } = require("../../out/language");
  const languageRequests = [];
  const languageClient = {
    isOpen: true,
    async request(method, params) {
      languageRequests.push({ method, params });
      switch (method) {
        case "language.completion":
          return {
            items: [{
              displayText: "Server.HackAsync",
              kind: "Method",
              sortText: "0001",
              changes: [
                { start: 3, length: 2, newText: "Server.HackAsync" },
                { start: 0, length: 2, newText: "nb" },
              ],
              newCaretOffset: 19,
              detail: "Hack a server",
              documentation: "Runs a hack operation.",
              ramCost: 1.7,
            }],
          };
        case "language.hover":
          return {
            signature: "Task<bool> HackAsync()",
            documentation: "Attempts to hack the target.",
            ramCost: 1.7,
          };
        case "language.signatureHelp":
          return {
            activeSignature: 0,
            signatures: [{
              label: "ConnectAsync(string host, int port)",
              documentation: "Connects to a remote host.",
              activeParameter: 9,
              parameters: [
                { label: "host", documentation: "Target host." },
                { label: "port", documentation: "Target port." },
              ],
            }],
          };
        case "language.definition":
          return { file: "/scripts/lib/network.cx", line: 12, column: 7 };
        default:
          throw new Error("Unexpected language request: " + method);
      }
    },
  };
  const languageConnection = { activeClient: languageClient };
  const languageFileSystem = {
    getServerId: value => value.scheme === "nullbyte" && value.path.startsWith("/ironworks/")
      ? "ironworks-id"
      : undefined,
    getGamePath: value => value.scheme === "nullbyte" && value.path.startsWith("/ironworks/")
      ? value.path.slice("/ironworks/".length)
      : undefined,
    getServerHostname: id => id === "ironworks-id" ? "ironworks" : undefined,
  };
  const providers = createLanguageProviders(languageConnection, languageFileSystem);
  const sourceText = "nb.Se";
  const documentUri = uri("/ironworks/scripts/main.cx");
  const document = {
    uri: documentUri,
    version: 7,
    languageId: "csharp",
    isClosed: false,
    getText: () => sourceText,
    offsetAt: position => position.line === 0 ? position.character : sourceText.length,
    positionAt: offset => new vscode.Position(0, Math.min(offset, sourceText.length)),
  };
  const caret = new vscode.Position(0, 5);

  const completions = await providers.completion.provideCompletionItems(
    document, caret, new vscode.CancellationTokenSource().token,
    { triggerKind: vscode.CompletionTriggerKind.TriggerCharacter, triggerCharacter: "." },
  );
  assert.equal(completions.length, 1);
  assert.equal(completions[0].label, "Server.HackAsync");
  assert.equal(completions[0].kind, vscode.CompletionItemKind.Method);
  assert.match(completions[0].detail, /RAM: 1.7 GB/);
  assert.equal(completions[0].textEdit.newText, "Server.HackAsync");
  assert.equal(completions[0].additionalTextEdits.length, 1);
  const completionRequest = languageRequests.at(-1);
  assert.equal(completionRequest.method, "language.completion");
  assert.equal(completionRequest.params.serverId, "ironworks-id");
  assert.equal(completionRequest.params.fileName, "scripts/main.cx");
  assert.equal(completionRequest.params.documentId, documentUri.toString());
  assert.equal(completionRequest.params.sourceText, sourceText);
  assert.equal(completionRequest.params.caretOffset, 5);
  assert.equal(completionRequest.params.documentVersion, 7);
  assert.equal(completionRequest.params.triggerKind, "Insertion");
  assert.equal(completionRequest.params.triggerCharacter, ".");

  const hover = await providers.hover.provideHover(document, caret);
  assert.ok(hover instanceof vscode.Hover);
  assert.match(hover.contents[0].value, /Task<bool> HackAsync/);
  assert.match(hover.contents[0].value, /Attempts to hack the target/);
  assert.match(hover.contents[0].value, /RAM cost: \*\*1.7 GB\*\*/);
  assert.equal(languageRequests.at(-1).method, "language.hover");

  const signatureHelp = await providers.signatureHelp.provideSignatureHelp(document, caret);
  assert.ok(signatureHelp instanceof vscode.SignatureHelp);
  assert.equal(signatureHelp.activeSignature, 0);
  assert.equal(signatureHelp.activeParameter, 1);
  assert.equal(signatureHelp.signatures[0].label, "ConnectAsync(string host, int port)");
  assert.equal(signatureHelp.signatures[0].parameters[0].label, "host");
  assert.equal(languageRequests.at(-1).method, "language.signatureHelp");

  const definition = await providers.definition.provideDefinition(document, caret);
  assert.ok(definition instanceof vscode.Location);
  assert.equal(definition.uri.toString(), uri("/ironworks/scripts/lib/network.cx").toString());
  assert.equal(definition.range.start.line, 11);
  assert.equal(definition.range.start.character, 6);
  assert.equal(languageRequests.at(-1).method, "language.definition");

  // Missing server context and disconnected clients must not send protocol requests.
  const requestCount = languageRequests.length;
  const unmappedDocument = { ...document, uri: uri("/unknown/main.cx") };
  assert.deepEqual(await providers.completion.provideCompletionItems(
    unmappedDocument, caret, new vscode.CancellationTokenSource().token,
    { triggerKind: vscode.CompletionTriggerKind.Invoke },
  ), []);
  assert.equal(await providers.hover.provideHover(unmappedDocument, caret), undefined);
  assert.equal(await providers.signatureHelp.provideSignatureHelp(unmappedDocument, caret), undefined);
  assert.equal(await providers.definition.provideDefinition(unmappedDocument, caret), undefined);
  assert.equal(languageRequests.length, requestCount);

  const disconnectedProviders = createLanguageProviders(
    { activeClient: undefined },
    languageFileSystem,
  );
  assert.deepEqual(await disconnectedProviders.completion.provideCompletionItems(
    document, caret, new vscode.CancellationTokenSource().token,
    { triggerKind: vscode.CompletionTriggerKind.Invoke },
  ), []);
  assert.equal(await disconnectedProviders.hover.provideHover(document, caret), undefined);
  assert.equal(await disconnectedProviders.signatureHelp.provideSignatureHelp(document, caret), undefined);
  assert.equal(await disconnectedProviders.definition.provideDefinition(document, caret), undefined);
  assert.equal(languageRequests.length, requestCount);

  // Diagnostics mapping, aggregation and stale-response guards.
  const {
    aggregateDiagnosticGroups,
    isCurrentDiagnosticsResponse,
    toVsCodeDiagnostic,
  } = require("../../out/language");
  const targetUri = uri("/ironworks/scripts/lib/network.cx");
  const warning = toVsCodeDiagnostic({
    id: "NB2001",
    message: "Included-file warning",
    severity: "warning",
    line: 3,
    column: 4,
    endLine: 3,
    endColumn: 9,
  });
  const error = toVsCodeDiagnostic({
    id: "CS1002",
    message: "Expected semicolon",
    severity: "error",
    line: 5,
    column: 10,
    endLine: 5,
    endColumn: 10,
  });
  assert.equal(warning.severity, vscode.DiagnosticSeverity.Warning);
  assert.equal(warning.source, "NullByte");
  assert.equal(warning.code, "NB2001");
  assert.deepEqual(warning.range.start, new vscode.Position(2, 3));
  assert.deepEqual(warning.range.end, new vscode.Position(2, 8));
  assert.equal(error.severity, vscode.DiagnosticSeverity.Error);
  assert.deepEqual(error.range.start, new vscode.Position(4, 9));
  assert.deepEqual(error.range.end, new vscode.Position(4, 10));

  const firstResults = new Map([[
    targetUri.toString(),
    { uri: targetUri, diagnostics: [warning, error] },
  ]]);
  const secondResults = new Map([[
    targetUri.toString(),
    { uri: targetUri, diagnostics: [warning] },
  ]]);
  const aggregated = aggregateDiagnosticGroups([firstResults, secondResults]);
  assert.equal(aggregated.length, 1);
  assert.equal(aggregated[0][0].toString(), targetUri.toString());
  assert.equal(aggregated[0][1].length, 2, "duplicate included-file diagnostics should be deduplicated");
  assert.deepEqual(
    aggregated[0][1].map(item => item.code).sort(),
    ["CS1002", "NB2001"],
  );

  const requestClient = {};
  const currentResponse = {
    generation: 4,
    currentGeneration: 4,
    documentClosed: false,
    documentVersion: 8,
    responseVersion: 8,
    activeClient: requestClient,
    requestClient,
  };
  assert.equal(isCurrentDiagnosticsResponse(currentResponse), true);
  assert.equal(isCurrentDiagnosticsResponse({ ...currentResponse, currentGeneration: 5 }), false,
    "a newer diagnostics generation must reject the stale response");
  assert.equal(isCurrentDiagnosticsResponse({ ...currentResponse, documentVersion: 9 }), false,
    "a response for an older document version must be rejected");
  assert.equal(isCurrentDiagnosticsResponse({ ...currentResponse, documentClosed: true }), false,
    "responses for closed documents must be rejected");
  assert.equal(isCurrentDiagnosticsResponse({ ...currentResponse, activeClient: {} }), false,
    "responses from a disconnected/replaced client must be rejected");


  // Exercise the diagnostics controller lifecycle through its workspace and filesystem events.
  const { ScriptDiagnosticsController } = require("../../out/language");
  const openEmitter = new vscode.EventEmitter();
  const changeEmitter = new vscode.EventEmitter();
  const closeEmitter = new vscode.EventEmitter();
  const fileChangeEmitter = new vscode.EventEmitter();
  const lifecycleUri = uri("/home/main.cx");
  const lifecycleDocument = {
    uri: lifecycleUri,
    languageId: "csharp",
    version: 1,
    isClosed: false,
    getText: () => "Server.HackAsync();",
    offsetAt: position => position.character,
    validateRange: range => range,
  };
  const diagnosticsWorkspace = {
    textDocuments: [lifecycleDocument],
    onDidOpenTextDocument: openEmitter.event,
    onDidChangeTextDocument: changeEmitter.event,
    onDidCloseTextDocument: closeEmitter.event,
  };
  const diagnosticsFileSystem = {
    onDidChangeFile: fileChangeEmitter.event,
    getServerId: value => value.scheme === "nullbyte" && value.path.startsWith("/home/")
      ? "home-id"
      : undefined,
    getGamePath: value => value.scheme === "nullbyte" && value.path.startsWith("/home/")
      ? value.path.slice("/home/".length)
      : undefined,
    getServerHostname: id => id === "home-id" ? "home" : undefined,
  };
  let lifecycleMessage = "Initial included-file diagnostic";
  let lifecycleRequestCount = 0;
  const lifecycleClient = {
    isOpen: true,
    async request(method, params) {
      assert.equal(method, "language.diagnostics");
      assert.equal(params.fileName, "main.cx");
      assert.equal(params.openDocuments.length, 1);
      lifecycleRequestCount++;
      return [{
        id: "NB2001",
        message: lifecycleMessage,
        severity: "warning",
        line: 2,
        column: 3,
        file: "lib/included.cx",
        endLine: 2,
        endColumn: 8,
      }];
    },
  };
  const lifecycleConnection = { activeClient: lifecycleClient };
  let ramClearCount = 0;
  const lifecycleRamCodeLens = {
    refreshAll: () => undefined,
    clear: () => { ramClearCount++; },
  };
  const lifecycleController = new ScriptDiagnosticsController(
    lifecycleConnection,
    diagnosticsFileSystem,
    () => undefined,
    lifecycleRamCodeLens,
    diagnosticsWorkspace,
  );
  const includedUri = uri("/home/lib/included.cx");
  const waitForDiagnostics = () => new Promise(resolve => setTimeout(resolve, 400));

  lifecycleController.refreshAll();
  await waitForDiagnostics();
  assert.equal(lifecycleRequestCount, 1);
  assert.equal(
    lifecycleController.collection.get(includedUri)[0]?.message,
    "Initial included-file diagnostic",
  );

  // A change to an included file must re-run diagnostics for open scripts on that server.
  lifecycleMessage = "Updated included-file diagnostic";
  fileChangeEmitter.fire([{ uri: includedUri, type: vscode.FileChangeType.Changed }]);
  await waitForDiagnostics();
  assert.equal(lifecycleRequestCount, 2);
  assert.equal(
    lifecycleController.collection.get(includedUri)[0]?.message,
    "Updated included-file diagnostic",
  );

  // Disconnect clears published diagnostics and cancels pending work.
  lifecycleController.clear();
  assert.equal(lifecycleController.collection.get(includedUri).length, 0);
  assert.equal(ramClearCount, 1);

  // Reconnection with a new client repopulates diagnostics from a fresh request.
  let replacementClientRequests = 0;
  lifecycleConnection.activeClient = {
    isOpen: true,
    async request(method) {
      assert.equal(method, "language.diagnostics");
      replacementClientRequests++;
      return [{
        id: "NB2002",
        message: "Diagnostic after reconnect",
        severity: "error",
        line: 1,
        column: 1,
        file: "main.cx",
        endLine: 1,
        endColumn: 2,
      }];
    },
  };
  lifecycleController.refreshAll();
  await waitForDiagnostics();
  assert.equal(replacementClientRequests, 1);
  assert.equal(
    lifecycleController.collection.get(lifecycleUri)[0]?.message,
    "Diagnostic after reconnect",
  );

  // Closing the final open script removes its diagnostics from the Problems collection.
  lifecycleDocument.isClosed = true;
  diagnosticsWorkspace.textDocuments.splice(0, 1);
  closeEmitter.fire(lifecycleDocument);
  assert.equal(lifecycleController.collection.get(lifecycleUri).length, 0);
  lifecycleController.dispose();
  openEmitter.dispose();
  changeEmitter.dispose();
  closeEmitter.dispose();
  fileChangeEmitter.dispose();

  console.log("VS Code filesystem, language-provider and diagnostics Extension Host tests passed.");
};
