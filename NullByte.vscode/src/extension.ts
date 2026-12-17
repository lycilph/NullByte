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
