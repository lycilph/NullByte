export const protocolId = "nullbyte.external";
export const protocolVersion = { major: 1, minor: 3 } as const;

export interface RequestEnvelope {
  requestId: string;
  method: string;
  params?: unknown;
}

export interface ErrorPayload {
  code: string;
  message: string;
}

export interface ServerNotification<T = unknown> {
  method: string;
  params?: T;
}

export type ServerMessage<T = unknown> = ResponseEnvelope<T> | ServerNotification;

export interface ResponseEnvelope<T = unknown> {
  requestId: string;
  result?: T;
  error?: ErrorPayload;
}

export class ProtocolError extends Error {
  constructor(
    readonly code: string,
    message: string,
  ) {
    super(message);
    this.name = "ProtocolError";
  }
}

/** Whether a protocol error means the requested file or directory does not exist. */
export function isMissingPathError(error: unknown): error is ProtocolError {
  return error instanceof ProtocolError &&
    (error.code === "file-not-found" || error.code === "directory-not-found");
}

export function createRequest(
  requestId: string,
  method: string,
  params?: unknown,
): RequestEnvelope {
  if (!requestId.trim()) throw new Error("A request identifier is required.");
  if (!method.trim()) throw new Error("A protocol method is required.");
  return params === undefined ? { requestId, method } : { requestId, method, params };
}

export function parseServerMessage<T = unknown>(input: string): ServerMessage<T> {
  let value: unknown;
  try { value = JSON.parse(input); }
  catch { throw new ProtocolError("invalid-message", "The game returned invalid JSON."); }
  if (isRecord(value) && typeof value.method === "string" && !("requestId" in value)) {
    return { method: value.method, params: value.params as T };
  }
  return parseResponse<T>(input);
}

export function parseResponse<T = unknown>(input: string): ResponseEnvelope<T> {
  let value: unknown;
  try {
    value = JSON.parse(input);
  } catch {
    throw new ProtocolError("invalid-response", "The game returned invalid JSON.");
  }

  if (!isRecord(value) || typeof value.requestId !== "string" || !value.requestId) {
    throw new ProtocolError("invalid-response", "The game returned an invalid response envelope.");
  }

  if (value.error !== undefined) {
    if (!isRecord(value.error) || typeof value.error.code !== "string" ||
        typeof value.error.message !== "string") {
      throw new ProtocolError("invalid-response", "The game returned a malformed protocol error.");
    }
    return {
      requestId: value.requestId,
      error: { code: value.error.code, message: value.error.message },
    };
  }

  if (!("result" in value)) {
    throw new ProtocolError("invalid-response", "The response contains neither a result nor an error.");
  }

  return { requestId: value.requestId, result: value.result as T };
}

export function isRecord(value: unknown): value is Record<string, any> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}
