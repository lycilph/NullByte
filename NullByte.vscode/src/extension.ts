import * as vscode from "vscode";
import { appendFileSync, mkdirSync, readFileSync, statSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { IntegrationController, ConnectionState } from "./connection";
import { GameFileSystemProvider } from "./filesystem";
import { registerLanguageFeatures, ScriptDiagnosticsController } from "./language";
import { parseScriptArguments } from "./scriptArguments";
import { shouldResumeConnection } from "./connectionIntent";
import { isLaunchUri } from "./launchUri";

let controller: IntegrationController | undefined;

export function activate(context: vscode.ExtensionContext): void {
  console.log("[NullByte] activate() entered.");
  try {
    activateCore(context);
    console.log("[NullByte] activate() completed.");
  } catch (error) {
    console.error("[NullByte] activate() failed.", error);
    throw error;
  }
}

function activateCore(context: vscode.ExtensionContext): void {
  const output = vscode.window.createOutputChannel("NullByte");
  const diagnosticsLogPath = join(context.globalStorageUri.fsPath, "diagnostics.log");
  mkdirSync(dirname(diagnosticsLogPath), { recursive: true });

  // Keep the diagnostic log across extension-host restarts, but bound its size.
  try {
    const maximumLogBytes = 2 * 1024 * 1024;
    const retainedLogBytes = 1024 * 1024;
    if (statSync(diagnosticsLogPath).size > maximumLogBytes) {
      const existing = readFileSync(diagnosticsLogPath);
      writeFileSync(diagnosticsLogPath, existing.subarray(-retainedLogBytes));
    }
  } catch (error) {
    if ((error as NodeJS.ErrnoException).code !== "ENOENT") {
      console.error("[NullByte] Could not inspect the persistent diagnostic log.", error);
    }
  }

  const log = (message: string): void => {
    const entry = `[${new Date().toISOString()}] ${message}`;
    output.appendLine(entry);
    try {
      appendFileSync(diagnosticsLogPath, `${entry}\n`, "utf8");
    } catch (error) {
      console.error("[NullByte] Could not write the persistent diagnostic log.", error);
    }
  };
  log(`Persistent diagnostic log: ${diagnosticsLogPath}`);

  const status = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Left, 50);
  status.command = "nullbyte.connect";
  status.tooltip = "NullByte external integration";
  status.show();

  const config = vscode.workspace.getConfiguration("nullbyte.connection");
  const pollInterval = config.get<number>("discoveryPollIntervalMs", 1500);
  const requestTimeout = config.get<number>("requestTimeoutMs", 10000);

  let fileSystem: GameFileSystemProvider | undefined;
  let diagnostics: ScriptDiagnosticsController | undefined;
  let replaceWorkspaceOnNextConnection = false;
  const connectionIntentKey = "connectionRequested";
  updateStatus(status, "stopped");
  const requestConnection = async (): Promise<void> => {
    await context.globalState.update(connectionIntentKey, true);
    replaceWorkspaceOnNextConnection = true;
    controller?.start();
  };
  controller = new IntegrationController(
    (state, detail) => {
      log(`Connection state: ${state}${detail ? ` (${detail})` : ""}; ${controller?.describeConnection() ?? "controller initializing"}.`);
      updateStatus(status, state, detail);
      if (state === "connected") {
        if (replaceWorkspaceOnNextConnection) {
          replaceWorkspaceOnNextConnection = false;
          void (async () => {
            try {
              await fileSystem?.ensureWorkspaceFolder();
              log("Replaced the current workspace with NullByte after connecting.");
              await fileSystem?.refreshAll();
              await diagnostics?.refreshAll();
            } catch (error) {
              log(`Could not open the NullByte workspace: ${error instanceof Error ? error.message : String(error)}`);
            }
          })();
        } else {
          const refresh = fileSystem?.refreshAll();
          if (refresh) void refresh.then(() => diagnostics?.refreshAll());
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

  log("Registering NullByte commands.");
  const connectCommand = vscode.commands.registerCommand("nullbyte.connect", async () => {
    log(`Connect command invoked; ${controller?.describeConnection() ?? "controller unavailable"}.`);
    if (controller?.connected) {
      await context.globalState.update(connectionIntentKey, false);
      replaceWorkspaceOnNextConnection = false;
      controller.stop();
      vscode.window.showInformationMessage("Disconnected from NullByte.");
    } else {
      await requestConnection();
    }
  });
  context.subscriptions.push(
    connectCommand,
    vscode.window.registerUriHandler({
      handleUri: async (uri) => {
        if (!isLaunchUri(uri)) return;
        log(`Launch URI received: ${uri.toString()}`);
        if (controller?.connected) {
          await fileSystem?.ensureWorkspaceFolder();
          await fileSystem?.refreshAll();
          return;
        }
        await requestConnection();
      },
    }),
    vscode.commands.registerCommand("nullbyte.disconnect", async () => {
      await context.globalState.update(connectionIntentKey, false);
      replaceWorkspaceOnNextConnection = false;
      controller?.stop();
    }),
    vscode.commands.registerCommand("nullbyte.openWorkspace", async () => {
      const client = controller?.activeClient;
      if (!client?.isOpen) {
        vscode.window.showWarningMessage("Connect to a running NullByte game first.");
        return;
      }
      try {
        await fileSystem?.ensureWorkspaceFolder();
        await fileSystem?.refreshAll();
      } catch (error) {
        vscode.window.showErrorMessage(`Could not open the NullByte workspace: ${error instanceof Error ? error.message : String(error)}`);
      }
    }),
    vscode.commands.registerCommand("nullbyte.showOutput", () => output.show()),
    vscode.commands.registerCommand("nullbyte.showDiagnosticsLog", async () => {
      const document = await vscode.workspace.openTextDocument(vscode.Uri.file(diagnosticsLogPath));
      await vscode.window.showTextDocument(document, { preview: false });
    }),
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
  log("NullByte commands registered.");

  const connectionRequested = context.globalState.get<boolean>(connectionIntentKey, false);
  if (shouldResumeConnection(connectionRequested, vscode.workspace.workspaceFolders)) {
    log("Resuming the previously requested connection in the restored NullByte workspace.");
    controller.start();
  }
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

  if (!client.capabilities.includes("scripts.run")) {
    vscode.window.showWarningMessage("The connected NullByte game does not support script execution through VS Code. Update the game to a protocol 1.3-compatible build.");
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
