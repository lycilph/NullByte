import assert from "node:assert/strict";
import test from "node:test";
import { isGameScriptUri } from "../src/documents";

test("isGameScriptUri_WhenNullByteCxDocument_ReturnsTrue", () => {
  assert.equal(isGameScriptUri({ scheme: "nullbyte", path: "/home/main.cx" }), true);
});

test("isGameScriptUri_WhenCxExtensionHasDifferentCase_ReturnsTrue", () => {
  assert.equal(isGameScriptUri({ scheme: "nullbyte", path: "/home/main.CX" }), true);
});

test("isGameScriptUri_WhenOrdinaryFileUri_ReturnsFalse", () => {
  assert.equal(isGameScriptUri({ scheme: "file", path: "/home/main.cx" }), false);
});

test("isGameScriptUri_WhenNullByteNonScriptDocument_ReturnsFalse", () => {
  assert.equal(isGameScriptUri({ scheme: "nullbyte", path: "/home/readme.txt" }), false);
});
