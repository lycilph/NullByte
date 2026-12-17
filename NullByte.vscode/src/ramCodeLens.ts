import * as vscode from "vscode";
import { IntegrationController } from "./connection";
import { GameFileSystemProvider } from "./filesystem";
import { isGameScriptUri } from "./documents";

interface RamCostPayload {
  totalGb: number | null;
  diagnostics: { id: string; message: string; severity: "warning" | "error"; file?: string | null }[];
}

interface RamCostRequest {
  serverId: string;
  documentId: string;
  fileName: string;
  sourceText: string;
  caretOffset: number;
  documentVersion: number;
  openDocuments: { path: string; sourceText: string }[];
}

interface CachedRamCost {
  version: number;
  title: string;
}

class RamCostCodeLens extends vscode.CodeLens {
  constructor(
    range: vscode.Range,
    readonly documentUri: vscode.Uri,
    readonly documentVersion: number,
  ) {
    super(range);
  }
}

/**
 * Resolves the script RAM cost asynchronously and keeps CodeLens values current
 * as open scripts and their included files change.
 */
export class RamCostCodeLensController implements vscode.Disposable {
  private readonly emitter = new vscode.EventEmitter<void>();
  readonly onDidChangeCodeLenses = this.emitter.event;
  private readonly subscriptions: vscode.Disposable[] = [];
  private readonly cache = new Map<string, CachedRamCost>();
  private readonly generations = new Map<string, number>();
  private readonly pending = new Map<string, Promise<string>>();

  constructor(
    private readonly connection: IntegrationController,
    private readonly fileSystem: GameFileSystemProvider,
    private readonly log: (message: string) => void,
  ) {
    this.subscriptions.push(
      vscode.workspace.onDidOpenTextDocument(document => {
        if (isGameScript(document)) this.invalidateServerFor(document);
      }),
      vscode.workspace.onDidChangeTextDocument(event => {
        if (isGameScript(event.document)) this.invalidateServerFor(event.document);
      }),
      vscode.workspace.onDidCloseTextDocument(document => {
        if (!isGameScript(document)) return;
        const key = document.uri.toString();
        this.cache.delete(key);
        this.generations.set(key, (this.generations.get(key) ?? 0) + 1);
        this.emitter.fire();
      }),
      this.fileSystem.onDidChangeFile(events => {
        const serverIds = new Set<string>();
        let refreshAll = false;
        for (const event of events) {
          const serverId = this.fileSystem.getServerId(event.uri);
          if (serverId) serverIds.add(serverId);
          else if (event.uri.scheme === "nullbyte" && event.uri.path === "/") refreshAll = true;
        }
        if (refreshAll) this.refreshAll();
        else {
          for (const document of vscode.workspace.textDocuments) {
            if (isGameScript(document) &&
                serverIds.has(this.fileSystem.getServerId(document.uri) ?? "")) {
              this.invalidate(document);
            }
          }
        }
      }),
    );
  }

  provideCodeLenses(document: vscode.TextDocument): vscode.CodeLens[] {
    if (!isGameScript(document)) return [];
    return [new RamCostCodeLens(new vscode.Range(0, 0, 0, 0), document.uri, document.version)];
  }

  async resolveCodeLens(
    lens: vscode.CodeLens,
    token: vscode.CancellationToken,
  ): Promise<vscode.CodeLens> {
    if (!(lens instanceof RamCostCodeLens)) return lens;
    const document = vscode.workspace.textDocuments.find(
      candidate => candidate.uri.toString() === lens.documentUri.toString(),
    );
    if (!document || document.isClosed || token.isCancellationRequested) return lens;

    if (document.version !== lens.documentVersion) {
      lens.command = { title: "RAM: Calculating…", command: "nullbyte.calculateRamCost", arguments: [document.uri] };
      return lens;
    }

    const key = document.uri.toString();
    const cached = this.cache.get(key);
    let title: string;
    if (cached?.version === document.version) {
      title = cached.title;
    } else {
      title = await this.calculate(document);
    }

    if (token.isCancellationRequested || document.isClosed || document.version !== lens.documentVersion) {
      return lens;
    }

    lens.command = {
      title,
      command: "nullbyte.calculateRamCost",
      arguments: [document.uri],
      tooltip: title === "RAM: Unavailable"
        ? "RAM analysis failed. Select to view the analysis result."
        : "Static RAM cost. Select to view the component breakdown.",
    };
    return lens;
  }

  refreshAll(): void {
    for (const document of vscode.workspace.textDocuments) {
      if (isGameScript(document)) this.invalidate(document);
    }
  }

  clear(): void {
    this.cache.clear();
    for (const key of this.generations.keys()) {
      this.generations.set(key, (this.generations.get(key) ?? 0) + 1);
    }
    this.pending.clear();
    this.emitter.fire();
  }

  dispose(): void {
    this.clear();
    this.emitter.dispose();
    for (const subscription of this.subscriptions) subscription.dispose();
  }

  private invalidateServerFor(document: vscode.TextDocument): void {
    const serverId = this.fileSystem.getServerId(document.uri);
    if (!serverId) {
      this.invalidate(document);
      return;
    }
    for (const candidate of vscode.workspace.textDocuments) {
      if (isGameScript(candidate) && this.fileSystem.getServerId(candidate.uri) === serverId) {
        this.invalidate(candidate);
      }
    }
  }

  private invalidate(document: vscode.TextDocument): void {
    const key = document.uri.toString();
    this.cache.delete(key);
    this.pending.delete(key);
    this.generations.set(key, (this.generations.get(key) ?? 0) + 1);
    this.emitter.fire();
  }

  private async calculate(document: vscode.TextDocument): Promise<string> {
    const key = document.uri.toString();
    const existing = this.pending.get(key);
    if (existing) return existing;

    const generation = this.generations.get(key) ?? 0;
    const task = this.calculateCore(document, key, generation);
    this.pending.set(key, task);
    try {
      return await task;
    } finally {
      if (this.pending.get(key) === task) this.pending.delete(key);
    }
  }

  private async calculateCore(
    document: vscode.TextDocument,
    key: string,
    generation: number,
  ): Promise<string> {
    await delay(300);
    if (document.isClosed || this.generations.get(key) !== generation) return "RAM: Calculating…";

    const client = this.connection.activeClient;
    const serverId = this.fileSystem.getServerId(document.uri);
    const fileName = this.fileSystem.getGamePath(document.uri);
    if (!client?.isOpen || !serverId || !fileName) return this.store(key, document, generation, "RAM: Unavailable");

    const params: RamCostRequest = {
      serverId,
      documentId: document.uri.toString(),
      fileName,
      sourceText: document.getText(),
      caretOffset: 0,
      documentVersion: document.version,
      openDocuments: vscode.workspace.textDocuments
        .filter(candidate => candidate.uri.scheme === "nullbyte" &&
          this.fileSystem.getServerId(candidate.uri) === serverId)
        .flatMap(candidate => {
          const path = this.fileSystem.getGamePath(candidate.uri);
          return path ? [{ path, sourceText: candidate.getText() }] : [];
        }),
    };

    try {
      const result = await client.request<RamCostPayload>("language.ramCost", params);
      if (document.isClosed ||
          document.version !== params.documentVersion ||
          this.generations.get(key) !== generation ||
          this.connection.activeClient !== client) return "RAM: Calculating…";

      for (const diagnostic of result.diagnostics) {
        this.log(`RAM analysis ${diagnostic.severity} ${diagnostic.id} in '${diagnostic.file ?? fileName}': ${diagnostic.message}`);
      }
      const hasErrors = result.diagnostics.some(diagnostic => diagnostic.severity === "error");
      if (result.totalGb === null || hasErrors) {
        return this.store(key, document, generation, "RAM: Unavailable");
      }

      return this.store(key, document, generation, `RAM: ${result.totalGb.toFixed(2)} GB`);
    } catch (error) {
      if (this.generations.get(key) === generation) {
        this.log(`RAM CodeLens request failed for '${document.uri.toString()}': ${error instanceof Error ? error.message : String(error)}`);
      }
      return this.store(key, document, generation, "RAM: Unavailable");
    }
  }

  private store(
    key: string,
    document: vscode.TextDocument,
    generation: number,
    title: string,
  ): string {
    if (!document.isClosed && this.generations.get(key) === generation) {
      this.cache.set(key, { version: document.version, title });
    }
    return title;
  }
}

function isGameScript(document: vscode.TextDocument): boolean {
  return isGameScriptUri(document.uri);
}

function delay(milliseconds: number): Promise<void> {
  return new Promise(resolve => setTimeout(resolve, milliseconds));
}
