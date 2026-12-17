import * as vscode from "vscode";
import { IntegrationController } from "./connection";
import { GameFileSystemProvider } from "./filesystem";
import { isGameScriptUri } from "./documents";
import { RamCostCodeLensController } from "./ramCodeLens";

interface LanguageRequest {
  serverId: string;
  documentId: string;
  fileName: string;
  sourceText: string;
  caretOffset: number;
  documentVersion: number;
  openDocuments: { path: string; sourceText: string }[];
}

export function createLanguageProviders(
  connection: IntegrationController,
  fileSystem: GameFileSystemProvider,
) {
  return {
    completion: {
      async provideCompletionItems(document: vscode.TextDocument, position: vscode.Position, _token: vscode.CancellationToken, completionContext: vscode.CompletionContext) {
        const request = createLanguageRequest(document, position, connection, fileSystem);
        if (!request) return [];
        const triggerKind = completionContext.triggerKind === vscode.CompletionTriggerKind.TriggerCharacter
          ? "Insertion"
          : "Invoke";
        const result = await request.client.request<{
          items: {
            displayText: string;
            kind: string;
            sortText: string;
            changes: { start: number; length: number; newText: string }[];
            newCaretOffset: number;
            detail?: string;
            documentation?: string;
            ramCost?: number;
          }[];
        }>("language.completion", {
          ...request.params,
          triggerKind,
          triggerCharacter: completionContext.triggerCharacter ?? null,
        });

        return result.items.map(item => {
          const completion = new vscode.CompletionItem(item.displayText, completionKind(item.kind));
          completion.sortText = item.sortText;
          completion.detail = item.detail;
          completion.documentation = item.documentation;
          const edits = item.changes.map(change => new vscode.TextEdit(
            new vscode.Range(
              document.positionAt(change.start),
              document.positionAt(change.start + change.length),
            ),
            change.newText,
          ));
          if (edits.length > 0) {
            completion.textEdit = edits[0];
            completion.additionalTextEdits = edits.slice(1);
          }
          if (item.ramCost !== undefined) {
            completion.detail = [completion.detail, `RAM: ${item.ramCost} GB`].filter(Boolean).join(" · ");
          }
          return completion;
        });
      },
    },
    hover: {
      async provideHover(document: vscode.TextDocument, position: vscode.Position) {
        const request = createLanguageRequest(document, position, connection, fileSystem);
        if (!request) return undefined;
        const result = await request.client.request<{
          signature: string;
          documentation?: string;
          ramCost?: number;
        } | null>("language.hover", request.params);
        if (!result) return undefined;
        const markdown = new vscode.MarkdownString();
        markdown.appendCodeblock(result.signature, "csharp");
        if (result.documentation) markdown.appendMarkdown(result.documentation);
        if (result.ramCost !== undefined) markdown.appendMarkdown(`\n\nRAM cost: **${result.ramCost} GB**`);
        return new vscode.Hover(markdown);
      },
    },
    signatureHelp: {
      async provideSignatureHelp(document: vscode.TextDocument, position: vscode.Position) {
        const request = createLanguageRequest(document, position, connection, fileSystem);
        if (!request) return undefined;
        const result = await request.client.request<{
          signatures: {
            label: string;
            documentation?: string;
            activeParameter: number;
            parameters: { label: string; documentation?: string }[];
          }[];
          activeSignature: number;
        } | null>("language.signatureHelp", request.params);
        if (!result) return undefined;
        const help = new vscode.SignatureHelp();
        help.activeSignature = result.activeSignature;
        help.signatures = result.signatures.map(signature => {
          const item = new vscode.SignatureInformation(signature.label, signature.documentation);
          item.parameters = signature.parameters.map(parameter =>
            new vscode.ParameterInformation(parameter.label, parameter.documentation));
          return item;
        });
        const active = help.signatures[help.activeSignature];
        help.activeParameter = active?.parameters.length
          ? Math.min(result.signatures[result.activeSignature]?.activeParameter ?? 0, active.parameters.length - 1)
          : 0;
        return help;
      },
    },
    definition: {
      async provideDefinition(document: vscode.TextDocument, position: vscode.Position) {
        const request = createLanguageRequest(document, position, connection, fileSystem);
        if (!request) return undefined;
        const result = await request.client.request<{
          file?: string | null;
          line: number;
          column: number;
        } | null>("language.definition", request.params);
        if (!result) return undefined;
        const hostname = fileSystem.getServerHostname(request.params.serverId);
        if (!hostname) return undefined;
        const path = (result.file ?? request.params.fileName).replace(/^\//, "");
        const uri = vscode.Uri.from({
          scheme: "nullbyte",
          path: `/${hostname}/${path}`,
        });
        return new vscode.Location(uri, new vscode.Position(Math.max(0, result.line - 1), Math.max(0, result.column - 1)));
      },
    },
  };
}

export function registerLanguageFeatures(
  context: vscode.ExtensionContext,
  connection: IntegrationController,
  fileSystem: GameFileSystemProvider,
  log: (message: string) => void,
): ScriptDiagnosticsController {
  const selector: vscode.DocumentSelector = { scheme: "nullbyte", language: "csharp" };

  const providers = createLanguageProviders(connection, fileSystem);
  context.subscriptions.push(
    vscode.languages.registerCompletionItemProvider(selector, providers.completion, ".", "(", ","),
    vscode.languages.registerHoverProvider(selector, providers.hover),
    vscode.languages.registerSignatureHelpProvider(
      selector,
      providers.signatureHelp,
      { triggerCharacters: ["(", ","], retriggerCharacters: [",", ")"] },
    ),
    vscode.languages.registerDefinitionProvider(selector, providers.definition),
  );

  const ramCodeLens = new RamCostCodeLensController(connection, fileSystem, log);
  context.subscriptions.push(
    ramCodeLens,
    vscode.languages.registerCodeLensProvider(selector, {
      onDidChangeCodeLenses: ramCodeLens.onDidChangeCodeLenses,
      provideCodeLenses: document => {
        if (!isGameScript(document)) return [];
        const actions = [
          new vscode.CodeLens(new vscode.Range(0, 0, 0, 0), {
            title: "Run",
            command: "nullbyte.runScript",
            arguments: [document.uri],
          }),
          new vscode.CodeLens(new vscode.Range(0, 0, 0, 0), {
            title: "Run with Arguments",
            command: "nullbyte.runScriptWithArguments",
            arguments: [document.uri],
          }),
        ];
        return [...ramCodeLens.provideCodeLenses(document), ...actions];
      },
      resolveCodeLens: (codeLens, token) => ramCodeLens.resolveCodeLens(codeLens, token),
    }),
    vscode.commands.registerCommand("nullbyte.calculateRamCost", async (uri?: vscode.Uri) => {
      const document = uri
        ? await vscode.workspace.openTextDocument(uri)
        : vscode.window.activeTextEditor?.document;
      if (!document || !isGameScript(document)) {
        vscode.window.showWarningMessage("Open a NullByte .cx script to calculate its RAM cost.");
        return;
      }

      const request = createLanguageRequest(
        document, new vscode.Position(0, 0), connection, fileSystem);
      if (!request) {
        vscode.window.showWarningMessage("Connect to a running NullByte game before calculating RAM cost.");
        return;
      }

      try {
        const result = await request.client.request<RamCostPayload>(
          "language.ramCost",
          request.params,
        );
        for (const diagnostic of result.diagnostics) {
          log(`RAM analysis ${diagnostic.severity} ${diagnostic.id} in '${diagnostic.file ?? request.params.fileName}': ${diagnostic.message}`);
        }

        const firstError = result.diagnostics.find(diagnostic => diagnostic.severity === "error");
        if (result.totalGb === null || firstError) {
          const message = firstError?.message ?? "RAM analysis did not produce a result.";
          vscode.window.showWarningMessage(`Could not calculate RAM cost: ${message}`);
          return;
        }

        log(`RAM cost for '${document.uri.toString()}': ${result.totalGb.toFixed(2)} GB`);
        for (const component of result.breakdown) {
          log(`  ${component.label}: ${component.costGb.toFixed(2)} GB`);
        }
        vscode.window.showInformationMessage(
          `RAM cost: ${result.totalGb.toFixed(2)} GB`);
      } catch (error) {
        const message = error instanceof Error ? error.message : String(error);
        log(`RAM cost request failed for '${document.uri.toString()}': ${message}`);
        vscode.window.showErrorMessage(`Could not calculate RAM cost: ${message}`);
      }
    }),
  );

  const diagnostics = new ScriptDiagnosticsController(connection, fileSystem, log, ramCodeLens);
  context.subscriptions.push(diagnostics);
  return diagnostics;
}

interface RamCostPayload {
  totalGb: number | null;
  breakdown: { label: string; costGb: number }[];
  diagnostics: DiagnosticPayload[];
}

interface DiagnosticPayload {
  id: string;
  message: string;
  severity: "warning" | "error";
  line: number;
  column: number;
  file?: string | null;
  endLine: number;
  endColumn: number;
}

export interface PublishedDiagnostics {
  uri: vscode.Uri;
  diagnostics: vscode.Diagnostic[];
}

export class ScriptDiagnosticsController implements vscode.Disposable {
  private readonly collection = vscode.languages.createDiagnosticCollection("NullByte");
  private readonly subscriptions: vscode.Disposable[] = [];
  private readonly timers = new Map<string, NodeJS.Timeout>();
  private readonly generations = new Map<string, number>();
  private readonly results = new Map<string, Map<string, PublishedDiagnostics>>();

  constructor(
    private readonly connection: IntegrationController,
    private readonly fileSystem: GameFileSystemProvider,
    private readonly log: (message: string) => void,
    private readonly ramCodeLens: RamCostCodeLensController,
  ) {
    this.subscriptions.push(
      vscode.workspace.onDidOpenTextDocument(document => {
        if (!isGameScript(document)) return;
        const serverId = this.fileSystem.getServerId(document.uri);
        if (serverId) this.scheduleServer(serverId);
      }),
      vscode.workspace.onDidChangeTextDocument(event => {
        if (!isGameScript(event.document)) return;
        const serverId = this.fileSystem.getServerId(event.document.uri);
        if (serverId) this.scheduleServer(serverId);
      }),
      vscode.workspace.onDidCloseTextDocument(document => {
        if (!isGameScript(document)) return;
        const key = document.uri.toString();
        this.cancelScheduled(key);
        this.generations.delete(key);
        this.results.delete(key);
        this.publish();
        const serverId = this.fileSystem.getServerId(document.uri);
        if (serverId) this.scheduleServer(serverId);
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
        else for (const serverId of serverIds) this.scheduleServer(serverId);
      }),
    );
  }

  refreshAll(): void {
    this.ramCodeLens.refreshAll();
    for (const document of vscode.workspace.textDocuments) {
      if (isGameScript(document)) this.schedule(document);
    }
  }

  clear(): void {
    this.ramCodeLens.clear();
    for (const timer of this.timers.values()) clearTimeout(timer);
    this.timers.clear();
    this.generations.clear();
    this.results.clear();
    this.collection.clear();
  }

  dispose(): void {
    this.clear();
    this.collection.dispose();
    for (const subscription of this.subscriptions) subscription.dispose();
  }

  private scheduleServer(serverId: string): void {
    for (const document of vscode.workspace.textDocuments) {
      if (isGameScript(document) && this.fileSystem.getServerId(document.uri) === serverId) {
        this.schedule(document);
      }
    }
  }

  private schedule(document: vscode.TextDocument): void {
    const key = document.uri.toString();
    this.cancelScheduled(key);
    this.generations.set(key, (this.generations.get(key) ?? 0) + 1);
    const timer = setTimeout(() => {
      this.timers.delete(key);
      void this.refreshDocument(document, key, this.generations.get(key) ?? 0);
    }, 300);
    this.timers.set(key, timer);
  }

  private cancelScheduled(key: string): void {
    const timer = this.timers.get(key);
    if (timer) clearTimeout(timer);
    this.timers.delete(key);
  }

  private async refreshDocument(
    document: vscode.TextDocument,
    key: string,
    generation: number,
  ): Promise<void> {
    const request = createLanguageRequest(document, new vscode.Position(0, 0), this.connection, this.fileSystem);
    if (!request) return;

    try {
      const diagnostics = await request.client.request<DiagnosticPayload[]>(
        "language.diagnostics",
        request.params,
      );
      if (!isCurrentDiagnosticsResponse({
        generation,
        currentGeneration: this.generations.get(key),
        documentClosed: document.isClosed,
        documentVersion: document.version,
        responseVersion: request.params.documentVersion,
        activeClient: this.connection.activeClient,
        requestClient: request.client,
      })) return;

      const grouped = new Map<string, PublishedDiagnostics>();
      for (const item of diagnostics) {
        const path = (item.file || request.params.fileName).replace(/^\/+/, "");
        const targetDocument = this.findDocument(request.params.serverId, path);
        const uri = targetDocument?.uri ?? this.createGameUri(request.params.serverId, path);
        if (!uri) continue;

        const diagnostic = toVsCodeDiagnostic(item, targetDocument);
        const existing = grouped.get(uri.toString());
        if (existing) existing.diagnostics.push(diagnostic);
        else grouped.set(uri.toString(), { uri, diagnostics: [diagnostic] });
      }

      this.results.set(key, grouped);
      this.publish();
      const count = diagnostics.length;
      this.log(`Published ${count} diagnostic${count === 1 ? "" : "s"} for '${document.uri.toString()}'.`);
    } catch (error) {
      if (this.generations.get(key) === generation) {
        this.log(`Diagnostic request failed for '${document.uri.toString()}': ${error instanceof Error ? error.message : String(error)}`);
      }
    }
  }

  private findDocument(serverId: string, path: string): vscode.TextDocument | undefined {
    return vscode.workspace.textDocuments.find(document =>
      document.uri.scheme === "nullbyte" &&
      this.fileSystem.getServerId(document.uri) === serverId &&
      this.fileSystem.getGamePath(document.uri) === path);
  }

  private createGameUri(serverId: string, path: string): vscode.Uri | undefined {
    const hostname = this.fileSystem.getServerHostname(serverId);
    if (!hostname) return undefined;
    return vscode.Uri.from({ scheme: "nullbyte", path: `/${hostname}/${path}` });
  }

  private publish(): void {
    this.collection.clear();
    this.collection.set(aggregateDiagnosticGroups(this.results.values()));
  }
}

function isGameScript(document: vscode.TextDocument): boolean {
  return isGameScriptUri(document.uri);
}

export function toVsCodeDiagnostic(
  item: DiagnosticPayload,
  targetDocument?: vscode.TextDocument,
): vscode.Diagnostic {
  const startLine = Math.max(0, item.line - 1);
  const startCharacter = Math.max(0, item.column - 1);
  let endLine = item.endLine > 0 ? Math.max(startLine, item.endLine - 1) : startLine;
  let endCharacter = item.endColumn > 0 ? Math.max(0, item.endColumn - 1) : startCharacter + 1;
  if (endLine === startLine && endCharacter <= startCharacter) endCharacter = startCharacter + 1;

  const range = new vscode.Range(startLine, startCharacter, endLine, endCharacter);
  const diagnostic = new vscode.Diagnostic(
    targetDocument?.validateRange(range) ?? range,
    item.message,
    item.severity === "error" ? vscode.DiagnosticSeverity.Error : vscode.DiagnosticSeverity.Warning,
  );
  diagnostic.source = "NullByte";
  diagnostic.code = item.id;
  return diagnostic;
}

function createLanguageRequest(
  document: vscode.TextDocument,
  position: vscode.Position,
  connection: IntegrationController,
  fileSystem: GameFileSystemProvider,
): { client: NonNullable<IntegrationController["activeClient"]>; params: LanguageRequest } | undefined {
  const client = connection.activeClient;
  if (!client?.isOpen) return undefined;
  const serverId = fileSystem.getServerId(document.uri);
  const fileName = fileSystem.getGamePath(document.uri);
  if (!serverId || !fileName) return undefined;

  const openDocuments = vscode.workspace.textDocuments
    .filter(candidate => candidate.uri.scheme === "nullbyte" && fileSystem.getServerId(candidate.uri) === serverId)
    .flatMap(candidate => {
      const path = fileSystem.getGamePath(candidate.uri);
      return path ? [{ path, sourceText: candidate.getText() }] : [];
    });
  return {
    client,
    params: {
      serverId,
      documentId: document.uri.toString(),
      fileName,
      sourceText: document.getText(),
      caretOffset: document.offsetAt(position),
      documentVersion: document.version,
      openDocuments,
    },
  };
}

function completionKind(kind: string): vscode.CompletionItemKind {
  const normalized = kind.toLowerCase();
  if (normalized.includes("method") || normalized.includes("function")) return vscode.CompletionItemKind.Method;
  if (normalized.includes("property")) return vscode.CompletionItemKind.Property;
  if (normalized.includes("field")) return vscode.CompletionItemKind.Field;
  if (normalized.includes("class")) return vscode.CompletionItemKind.Class;
  if (normalized.includes("interface")) return vscode.CompletionItemKind.Interface;
  if (normalized.includes("namespace")) return vscode.CompletionItemKind.Module;
  if (normalized.includes("enum")) return vscode.CompletionItemKind.Enum;
  if (normalized.includes("keyword")) return vscode.CompletionItemKind.Keyword;
  if (normalized.includes("variable") || normalized.includes("parameter")) return vscode.CompletionItemKind.Variable;
  return vscode.CompletionItemKind.Text;
}


/** Accept a diagnostics response only while its originating document and connection are current. */
export function isCurrentDiagnosticsResponse(input: {
  generation: number;
  currentGeneration: number | undefined;
  documentClosed: boolean;
  documentVersion: number;
  responseVersion: number;
  activeClient: unknown;
  requestClient: unknown;
}): boolean {
  return input.currentGeneration === input.generation &&
    !input.documentClosed &&
    input.documentVersion === input.responseVersion &&
    input.activeClient === input.requestClient;
}

/** Merge per-document diagnostic results, deduplicating identical findings across open scripts. */
export function aggregateDiagnosticGroups(
  groups: Iterable<ReadonlyMap<string, PublishedDiagnostics>>,
): [vscode.Uri, vscode.Diagnostic[]][] {
  const aggregated = new Map<string, { uri: vscode.Uri; diagnostics: Map<string, vscode.Diagnostic> }>();
  for (const source of groups) {
    for (const [key, group] of source) {
      let target = aggregated.get(key);
      if (!target) {
        target = { uri: group.uri, diagnostics: new Map() };
        aggregated.set(key, target);
      }
      for (const diagnostic of group.diagnostics) {
        const range = diagnostic.range;
        const identity = [
          diagnostic.code,
          diagnostic.message,
          range.start.line,
          range.start.character,
          range.end.line,
          range.end.character,
        ].join(":");
        target.diagnostics.set(identity, diagnostic);
      }
    }
  }
  return [...aggregated.values()].map(item => [item.uri, [...item.diagnostics.values()]] as [vscode.Uri, vscode.Diagnostic[]]);
}

/** Convert the protocol's 1-based source positions and severity into VS Code diagnostics. */
export function toVsCodeDiagnostic(
  item: DiagnosticPayload,
  targetDocument?: vscode.TextDocument,
): vscode.Diagnostic {
  const startLine = Math.max(0, item.line - 1);
  const startCharacter = Math.max(0, item.column - 1);
  let endLine = item.endLine > 0 ? Math.max(startLine, item.endLine - 1) : startLine;
  let endCharacter = item.endColumn > 0 ? Math.max(0, item.endColumn - 1) : startCharacter + 1;
  if (endLine === startLine && endCharacter <= startCharacter) endCharacter = startCharacter + 1;

  const range = new vscode.Range(startLine, startCharacter, endLine, endCharacter);
  const diagnostic = new vscode.Diagnostic(
    targetDocument?.validateRange(range) ?? range,
    item.message,
    item.severity === "error" ? vscode.DiagnosticSeverity.Error : vscode.DiagnosticSeverity.Warning,
  );
  diagnostic.source = "NullByte";
  diagnostic.code = item.id;
  return diagnostic;
}
