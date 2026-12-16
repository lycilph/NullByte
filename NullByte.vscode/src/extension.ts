import * as vscode from "vscode";
import { IntegrationController, ConnectionState } from "./connection";
import { GameFileSystemProvider } from "./filesystem";
import { registerLanguageFeatures } from "./language";

let controller: IntegrationController | undefined;

export function activate(context: vscode.ExtensionContext): void {
  const output = vscode.window.createOutputChannel("NullByte");
  const status = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Left, 50);
  status.command = "nullbyte.connect";
  status.tooltip = "NullByte external integration";
  status.show();

  const config = vscode.workspace.getConfiguration("nullbyte.connection");
  const pollInterval = config.get<number>("discoveryPollIntervalMs", 1500);
  const requestTimeout = config.get<number>("requestTimeoutMs", 10000);

  let fileSystem: GameFileSystemProvider | undefined;
  controller = new IntegrationController(
    (state, detail) => {
      updateStatus(status, state, detail);
      if (state === "connected") {
        for (const folder of vscode.workspace.workspaceFolders ?? []) {
          if (folder.uri.scheme !== "nullbyte") continue;
          output.appendLine(`[${new Date().toLocaleTimeString()}] Refreshing NullByte Explorer workspace '${folder.name}'.`);
          fileSystem?.refresh(folder.uri);
        }
      }
    },
    message => output.appendLine(`[${new Date().toLocaleTimeString()}] ${message}`),
    pollInterval,
    requestTimeout,
  );

  fileSystem = new GameFileSystemProvider(controller, message => output.appendLine(`[${new Date().toLocaleTimeString()}] ${message}`));
  context.subscriptions.push(
    output,
    status,
    vscode.workspace.registerFileSystemProvider("nullbyte", fileSystem, { isCaseSensitive: true }),
  );
  registerLanguageFeatures(context, controller);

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
        const workspace = await client.request<{
          serverId: string;
          hostname: string;
          currentDirectory: string;
        }>("workspace.get");
        const uri = vscode.Uri.from({ scheme: "nullbyte", authority: workspace.serverId, path: "/" });
        const exists = vscode.workspace.workspaceFolders?.some(folder => folder.uri.toString() === uri.toString());
        if (!exists) {
          const added = vscode.workspace.updateWorkspaceFolders(
            vscode.workspace.workspaceFolders?.length ?? 0,
            0,
            { uri, name: `NullByte: ${workspace.hostname}` },
          );
          if (!added) vscode.window.showErrorMessage("VS Code could not add the NullByte workspace folder.");
        }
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
