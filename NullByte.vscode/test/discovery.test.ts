import assert from "node:assert/strict";
import test from "node:test";
import { parseDiscoveryDocument } from "../src/discovery";

const validDiscovery = {
  protocolId: "nullbyte.external",
  protocolMajor: 1,
  protocolMinor: 0,
  endpoint: "ws://127.0.0.1:49152/",
  token: "test-token",
  instanceId: "instance-1",
  processId: 1234,
  processStartTime: "2026-12-16T10:00:00.0000000Z",
};

test("parseDiscoveryDocument_WhenValid_ReturnsValidatedDocument", () => {
  assert.deepEqual(parseDiscoveryDocument(validDiscovery), validDiscovery);
});

test("parseDiscoveryDocument_WhenEndpointIsNotLoopback_RejectsDocument", () => {
  assert.throws(() => parseDiscoveryDocument({
    ...validDiscovery,
    endpoint: "ws://192.168.1.10:49152/",
  }));
});

test("parseDiscoveryDocument_WhenProtocolIsUnsupported_RejectsDocument", () => {
  assert.throws(() => parseDiscoveryDocument({
    ...validDiscovery,
    protocolMajor: 2,
  }));
});
