import * as vscode from "vscode";
import { IntegrationController } from "./connection";
import { GameFileSystemProvider } from "./filesystem";

interface LanguageRequest {
  serverId: string;
  documentId: string;
  fileName: string;
  sourceText: string;
  caretOffset: number;
  documentVersion: number;
  openDocuments: { path: string; sourceText: string }[];
}

export function registerLanguageFeatures(
  context: vscode.ExtensionContext,
  connection: IntegrationController,
  fileSystem: GameFileSystemProvider,
): void {
  const selector: vscode.DocumentSelector = { scheme: "nullbyte", language: "csharp" };

  context.subscriptions.push(
    vscode.languages.registerCompletionItemProvider(selector, {
      async provideCompletionItems(document, position, _token, completionContext) {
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
    }, ".", "(", ","),
    vscode.languages.registerHoverProvider(selector, {
      async provideHover(document, position) {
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
    }),
    vscode.languages.registerSignatureHelpProvider(selector, {
      async provideSignatureHelp(document, position) {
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
    }, { triggerCharacters: ["(", ","], retriggerCharacters: [",", ")"] }),
    vscode.languages.registerDefinitionProvider(selector, {
      async provideDefinition(document, position) {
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
    }),
  );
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
