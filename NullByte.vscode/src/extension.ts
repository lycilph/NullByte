import * as vscode from "vscode";
import { IntegrationController, ConnectionState } from "./connection";
import { GameFileSystemProvider } from "./filesystem";
import { registerLanguageFeatures, ScriptDiagnosticsController } from "./language";

let controller: IntegrationController | undefined;

export function activate(context: vscode.ExtensionContext): void {
  const output = vscode.window.createOutputChannel("NullByte");
  const log = (message: string): void => output.appendLine(`[${new Date().toLocaleTimeString()}] ${message}`);
  const status = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Left, 50);
  status.command = "nullbyte.connect";
  status.tooltip = "NullByte external integration";
  status.show();

  const config = vscode.workspace.getConfiguration("nullbyte.connection");
  const pollInterval = config.get<number>("discoveryPollIntervalMs", 1500);
  const requestTimeout = config.get<number>("requestTimeoutMs", 10000);

  let fileSystem: GameFileSystemProvider | undefined;
  let diagnostics: ScriptDiagnosticsController | undefined;
  controller = new IntegrationController(
    (state, detail) => {
      updateStatus(status, state, detail);
      if (state === "connected") {
        try {
          fileSystem?.ensureWorkspaceFolder();
          const refresh = fileSystem?.refreshAll();
          if (refresh) void refresh.then(() => diagnostics?.refreshAll());
          log("Opened the NullByte workspace automatically after connecting.");
        } catch (error) {
          log(`Could not open the NullByte workspace automatically: ${error instanceof Error ? error.message : String(error)}`);
        }
      } else {
        diagnostics?.clear();
      }
    },
    log,
    pollInterval,
    requestTimeout,
  );

  fileSystem = new GameFileSystemProvider(controller, log);
  controller.onNotification((method, params) => fileSystem?.handleNotification(method, params));
  context.subscriptions.push(
    output,
    status,
    vscode.workspace.registerFileSystemProvider("nullbyte", fileSystem, { isCaseSensitive: true }),
    vscode.workspace.onDidOpenTextDocument(document => {
      void applyGameScriptLanguage(document, log);
    }),
  );
  diagnostics = registerLanguageFeatures(context, controller, fileSystem, log);

  // Documents can already be open when the extension activates (for example after reload).
  for (const document of vscode.workspace.textDocuments) {
    void applyGameScriptLanguage(document, log);
  }

  context.subscriptions.push(
    vscode.commands.registerCommand("nullbyte.connect", async () => {
      if (controller?.connected) {
        controller.stop();
        vscode.window.showInformationMessage("Disconnected from NullByte.");
      } else {
        controller?.start();
      }
    }),
    vscode.commands.registerCommand("nullbyte.disconnect", () => controller?.stop()),
    vscode.commands.registerCommand("nullbyte.openWorkspace", async () => {
      const client = controller?.activeClient;
      if (!client?.isOpen) {
        vscode.window.showWarningMessage("Connect to a running NullByte game first.");
        return;
      }
      try {
        fileSystem?.ensureWorkspaceFolder();
        await fileSystem?.refreshAll();
      } catch (error) {
        vscode.window.showErrorMessage(`Could not open the NullByte workspace: ${error instanceof Error ? error.message : String(error)}`);
      }
    }),
    vscode.commands.registerCommand("nullbyte.showOutput", () => output.show()),
    vscode.commands.registerCommand("nullbyte.runScript", async (uri?: vscode.Uri) => {
      await runGameScript(controller, fileSystem, uri, [], log);
    }),
    vscode.commands.registerCommand("nullbyte.runScriptWithArguments", async (uri?: vscode.Uri) => {
      const input = await vscode.window.showInputBox({
        title: "Run NullByte Script with Arguments",
        prompt: "Enter script arguments. Use quotes for arguments containing spaces.",
        placeHolder: 'hello "world with spaces" 42',
        ignoreFocusOut: true,
      });
      if (input === undefined) return;
      try {
        await runGameScript(controller, fileSystem, uri, parseScriptArguments(input), log);
      } catch (error) {
        vscode.window.showErrorMessage(error instanceof Error ? error.message : String(error));
      }
    }),
  );

  controller.start();
}

export function deactivate(): void {
  controller?.stop();
  controller = undefined;
}

async function applyGameScriptLanguage(
  document: vscode.TextDocument,
  log: (message: string) => void,
): Promise<void> {
  if (document.uri.scheme !== "nullbyte" || !document.uri.path.toLocaleLowerCase("en-US").endsWith(".cx")) {
    return;
  }
  if (document.languageId === "csharp") return;

  try {
    await vscode.languages.setTextDocumentLanguage(document, "csharp");
    log(`Set C# language mode for '${document.uri.toString()}'.`);
  } catch (error) {
    log(`Could not set C# language mode for '${document.uri.toString()}': ${error instanceof Error ? error.message : String(error)}`);
  }
}

function updateStatus(
  item: vscode.StatusBarItem,
  state: ConnectionState,
  detail?: string,
): void {
  const labels: Record<ConnectionState, string> = {
    stopped: "$(debug-disconnect) NullByte",
    discovering: "$(sync~spin) NullByte: searching",
    connecting: "$(sync~spin) NullByte: connecting",
    connected: "$(plug) NullByte: connected",
    waiting: "$(debug-restart) NullByte: reconnecting",
  };
  item.text = labels[state];
  item.tooltip = detail ?? "Click to connect or disconnect from NullByte.";
  item.backgroundColor = state === "connected"
    ? undefined
    : state === "waiting"
      ? new vscode.ThemeColor("statusBarItem.warningBackground")
      : undefined;
  item.command = state === "connected" ? "nullbyte.disconnect" : "nullbyte.connect";
}


interface ScriptRunResponse {
  succeeded: boolean;
  pid: number;
  failureMessage?: string | null;
  diagnostics: {
    id: string;
    message: string;
    severity: "warning" | "error";
    line: number;
    column: number;
    file?: string | null;
  }[];
}

async function runGameScript(
  integration: IntegrationController | undefined,
  provider: GameFileSystemProvider | undefined,
  uri: vscode.Uri | undefined,
  args: string[],
  log: (message: string) => void,
): Promise<void> {
  const document = uri
    ? await vscode.workspace.openTextDocument(uri)
    : vscode.window.activeTextEditor?.document;
  if (!document || document.uri.scheme !== "nullbyte" ||
      !document.uri.path.toLocaleLowerCase("en-US").endsWith(".cx")) {
    vscode.window.showWarningMessage("Open a NullByte .cx script before running it.");
    return;
  }

  const client = integration?.activeClient;
  if (!client?.isOpen) {
    vscode.window.showWarningMessage("Connect to a running NullByte game before running a script.");
    return;
  }

  const serverId = provider?.getServerId(document.uri);
  const fileName = provider?.getGamePath(document.uri);
  if (!serverId || !fileName) {
    vscode.window.showErrorMessage("The active document is not a valid NullByte game file.");
    return;
  }

  if (document.isDirty) {
    const saved = await document.save();
    if (!saved) {
      vscode.window.showWarningMessage("The script could not be saved, so it was not run.");
      return;
    }
  }

  try {
    const result = await client.request<ScriptRunResponse>("scripts.run", {
      serverId,
      fileName,
      arguments: args,
    });
    for (const diagnostic of result.diagnostics ?? []) {
      log(`Script ${diagnostic.severity} ${diagnostic.id} in '${diagnostic.file ?? fileName}' (${diagnostic.line},${diagnostic.column}): ${diagnostic.message}`);
    }

    if (!result.succeeded) {
      const message = result.failureMessage ?? `Could not run '${fileName}'.`;
      log(`Run failed for '${fileName}': ${message}`);
      vscode.window.showErrorMessage(message);
      return;
    }

    log(`Started '${fileName}' on server '${provider?.getServerHostname(serverId) ?? serverId}' (PID ${result.pid}).`);
    vscode.window.showInformationMessage(`Running ${fileName} (PID ${result.pid}).`);
  } catch (error) {
    const message = error instanceof Error ? error.message : String(error);
    log(`Run request failed for '${fileName}': ${message}`);
    vscode.window.showErrorMessage(`Could not run '${fileName}': ${message}`);
  }
}

/** Parses a command-line-style argument string while preserving quoted spaces. */
function parseScriptArguments(input: string): string[] {
  const result: string[] = [];
  let current = "";
  let quote: "'" | '"' | undefined;
  let escaped = false;
  let tokenStarted = false;

  for (const character of input) {
    if (escaped) {
      current += character;
      escaped = false;
      tokenStarted = true;
      continue;
    }
    if (character === "\\" && quote !== "'") {
      escaped = true;
      tokenStarted = true;
      continue;
    }
    if (quote) {
      if (character === quote) quote = undefined;
      else current += character;
      tokenStarted = true;
      continue;
    }
    if (character === "'" || character === '"') {
      quote = character;
      tokenStarted = true;
      continue;
    }
    if (/\\s/.test(character)) {
      if (tokenStarted) {
        result.push(current);
        current = "";
        tokenStarted = false;
      }
      continue;
    }
    current += character;
    tokenStarted = true;
  }

  if (escaped) current += "\\";
  if (quote) throw new Error("The script arguments contain an unclosed quote.");
  if (tokenStarted) result.push(current);
  return result;
}
