import { readFile } from "node:fs/promises";
import { homedir } from "node:os";
import { join } from "node:path";
import { isRecord, protocolId } from "./protocol";

export interface DiscoveryDocument {
  protocolId: string;
  protocolMajor: number;
  protocolMinor: number;
  endpoint: string;
  token: string;
  instanceId: string;
  processId: number;
  processStartTime: string;
}

export function getDiscoveryPath(): string {
  const localAppData = process.env.LOCALAPPDATA;
  return join(localAppData || join(homedir(), "AppData", "Local"), "NullByte", "integration.json");
}

export function parseDiscoveryDocument(value: unknown): DiscoveryDocument {
  if (!isRecord(value) ||
      value.protocolId !== protocolId ||
      !Number.isInteger(value.protocolMajor) ||
      !Number.isInteger(value.protocolMinor) ||
      typeof value.endpoint !== "string" ||
      typeof value.token !== "string" ||
      typeof value.instanceId !== "string" ||
      typeof value.processId !== "number" ||
      typeof value.processStartTime !== "string") {
    throw new Error("The NullByte integration discovery document is invalid or unsupported.");
  }

  const endpoint = new URL(value.endpoint);
  if (endpoint.protocol !== "ws:" || endpoint.hostname !== "127.0.0.1" ||
      endpoint.username || endpoint.password || endpoint.pathname !== "/") {
    throw new Error("The discovery document does not contain an allowed loopback WebSocket endpoint.");
  }
  if (value.protocolMajor !== 1 || value.protocolMinor < 0 ||
      !value.token || !value.instanceId || !Number.isInteger(value.processId)) {
    throw new Error("The discovery document contains unsupported protocol or process details.");
  }

  return {
    protocolId: value.protocolId,
    protocolMajor: value.protocolMajor,
    protocolMinor: value.protocolMinor,
    endpoint: endpoint.toString(),
    token: value.token,
    instanceId: value.instanceId,
    processId: value.processId,
    processStartTime: value.processStartTime,
  };
}

export async function readDiscoveryDocument(path = getDiscoveryPath()): Promise<DiscoveryDocument | undefined> {
  try {
    const content = await readFile(path, "utf8");
    return parseDiscoveryDocument(JSON.parse(content) as unknown);
  } catch (error) {
    if (isNodeError(error) && error.code === "ENOENT") return undefined;
    throw error;
  }
}

function isNodeError(error: unknown): error is NodeJS.ErrnoException {
  return error instanceof Error && "code" in error;
}
