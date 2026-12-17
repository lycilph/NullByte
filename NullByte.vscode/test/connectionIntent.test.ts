import assert from "node:assert/strict";
import test from "node:test";
import * as vscode from "vscode";
import { shouldResumeConnection } from "../src/connectionIntent";

const nullByteWorkspace = [{
  name: "NullByte",
  index: 0,
  uri: vscode.Uri.from({ scheme: "nullbyte", path: "/" }),
}] as vscode.WorkspaceFolder[];

test("shouldResumeConnection_IntentAndRestoredNullByteWorkspace_ReturnsTrue", () => {
  assert.equal(shouldResumeConnection(true, nullByteWorkspace), true);
});

test("shouldResumeConnection_IntentNotSet_ReturnsFalse", () => {
  assert.equal(shouldResumeConnection(false, nullByteWorkspace), false);
});

test("shouldResumeConnection_UnrelatedWorkspace_ReturnsFalse", () => {
  const unrelated = [{
    ...nullByteWorkspace[0],
    name: "Project",
    uri: vscode.Uri.file("C:/Projects/Game"),
  }] as vscode.WorkspaceFolder[];
  assert.equal(shouldResumeConnection(true, unrelated), false);
});

test("shouldResumeConnection_MultipleWorkspaceFolders_ReturnsFalse", () => {
  assert.equal(shouldResumeConnection(true, [...nullByteWorkspace, ...nullByteWorkspace]), false);
});

test("shouldResumeConnection_NullByteServerSubfolder_ReturnsFalse", () => {
  const serverFolder = [{
    ...nullByteWorkspace[0],
    uri: vscode.Uri.from({ scheme: "nullbyte", path: "/home" }),
  }] as vscode.WorkspaceFolder[];
  assert.equal(shouldResumeConnection(true, serverFolder), false);
});
