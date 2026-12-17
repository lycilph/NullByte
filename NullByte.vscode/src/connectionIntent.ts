import * as vscode from "vscode";

export function shouldResumeConnection(
  connectionRequested: boolean,
  workspaceFolders: readonly vscode.WorkspaceFolder[] | undefined,
): boolean {
  if (!connectionRequested || workspaceFolders?.length !== 1) return false;
  const folder = workspaceFolders[0];
  return folder.name === "NullByte" &&
    folder.uri.scheme === "nullbyte" &&
    folder.uri.authority.length === 0 &&
    folder.uri.path === "/";
}
