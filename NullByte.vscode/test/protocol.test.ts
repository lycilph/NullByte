import assert from "node:assert/strict";
import test from "node:test";
import { createRequest, parseResponse, ProtocolError } from "../src/protocol";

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
