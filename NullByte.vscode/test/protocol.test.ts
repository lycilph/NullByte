import assert from "node:assert/strict";
import test from "node:test";
import { createRequest, isMissingPathError, parseResponse, parseServerMessage, ProtocolError } from "../src/protocol";

test("createRequest_WithoutParams_OmitsParams", () => {
  assert.deepEqual(createRequest("request-1", "ping"), {
    requestId: "request-1",
    method: "ping",
  });
});

test("createRequest_WithParams_PreservesParams", () => {
  assert.deepEqual(createRequest("request-1", "files.read", { path: "scripts/main.cs" }), {
    requestId: "request-1",
    method: "files.read",
    params: { path: "scripts/main.cs" },
  });
});

test("parseResponse_WhenSuccessful_ReturnsResult", () => {
  assert.deepEqual(parseResponse<{ status: string }>('{"requestId":"r1","result":{"status":"ok"}}'), {
    requestId: "r1",
    result: { status: "ok" },
  });
});

test("parseResponse_WhenError_ReturnsStructuredError", () => {
  assert.deepEqual(parseResponse('{"requestId":"r1","error":{"code":"file-changed","message":"Changed"}}'), {
    requestId: "r1",
    error: { code: "file-changed", message: "Changed" },
  });
});

test("parseResponse_WhenMalformed_ThrowsProtocolError", () => {
  assert.throws(() => parseResponse("not-json"), ProtocolError);
  assert.throws(() => parseResponse('{"result":true}'), ProtocolError);
});


test("parseServerMessage_WhenFileChangeNotification_ReturnsNotification", () => {
  assert.deepEqual(parseServerMessage('{"method":"files.changed","params":{"path":"scripts/main.cs"}}'), {
    method: "files.changed",
    params: { path: "scripts/main.cs" },
  });
});

test("isMissingPathError_WhenFileOrDirectoryIsMissing_ReturnsTrue", () => {
  assert.equal(isMissingPathError(new ProtocolError("file-not-found", "Missing file")), true);
  assert.equal(isMissingPathError(new ProtocolError("directory-not-found", "Missing directory")), true);
});

test("isMissingPathError_WhenFailureIsNotMissingPath_ReturnsFalse", () => {
  assert.equal(isMissingPathError(new ProtocolError("unauthorized", "Denied")), false);
  assert.equal(isMissingPathError(new Error("Missing")), false);
});
