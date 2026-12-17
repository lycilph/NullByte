import assert from "node:assert/strict";
import test from "node:test";
import { shouldResumeConnection, WorkspaceFolderDescriptor } from "../src/connectionIntent";

const nullByteWorkspace: WorkspaceFolderDescriptor[] = [{
  name: "NullByte",
  uri: { scheme: "nullbyte", authority: "", path: "/" },
}];

test("shouldResumeConnection_IntentAndRestoredNullByteWorkspace_ReturnsTrue", () => {
  assert.equal(shouldResumeConnection(true, nullByteWorkspace), true);
});

test("shouldResumeConnection_IntentNotSet_ReturnsFalse", () => {
  assert.equal(shouldResumeConnection(false, nullByteWorkspace), false);
});

test("shouldResumeConnection_UnrelatedWorkspace_ReturnsFalse", () => {
  const unrelated = [{
    name: "Project",
    uri: { scheme: "file", authority: "", path: "/Projects/Game" },
  }];
  assert.equal(shouldResumeConnection(true, unrelated), false);
});

test("shouldResumeConnection_MultipleWorkspaceFolders_ReturnsFalse", () => {
  assert.equal(shouldResumeConnection(true, [...nullByteWorkspace, ...nullByteWorkspace]), false);
});

test("shouldResumeConnection_NullByteServerSubfolder_ReturnsFalse", () => {
  const serverFolder = [{
    name: "home",
    uri: { scheme: "nullbyte", authority: "", path: "/home" },
  }];
  assert.equal(shouldResumeConnection(true, serverFolder), false);
});
