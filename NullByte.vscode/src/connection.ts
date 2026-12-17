import WebSocket from "ws";
import { randomUUID } from "node:crypto";
import { DiscoveryDocument, readDiscoveryDocument } from "./discovery";
import { createRequest, parseServerMessage, protocolId, protocolVersion, ProtocolError } from "./protocol";

interface PendingRequest {
  resolve(value: unknown): void;
  reject(error: Error): void;
  timeout: NodeJS.Timeout;
}

export class ExternalIntegrationClient {
  private readonly pending = new Map<string, PendingRequest>();
  private socket?: WebSocket;
  capabilities: string[] = [];
  private notificationHandler?: (method: string, params: unknown) => void;
  private readonly pendingNotifications: { method: string; params: unknown }[] = [];
  private closedResolve!: () => void;
  private closeDescription = "connection has not closed";
  readonly closed = new Promise<void>(resolve => { this.closedResolve = resolve; });

  private constructor(
    readonly discovery: DiscoveryDocument,
    private readonly requestTimeoutMs: number,
  ) {}

  static async connect(
    discovery: DiscoveryDocument,
    requestTimeoutMs: number,
    onLog: (message: string) => void,
  ): Promise<ExternalIntegrationClient> {
    const client = new ExternalIntegrationClient(discovery, requestTimeoutMs);
    try {
      onLog(`Opening WebSocket to ${discovery.endpoint} for instance ${discovery.instanceId}.`);
      await client.open();
      onLog(`WebSocket opened for instance ${discovery.instanceId}; sending initialize request.`);
      const initialized = await client.request<InitializationResult>("initialize", {
        protocolId, protocolVersion,
      });
      if (initialized.protocolId !== protocolId ||
          initialized.protocolVersion?.major !== protocolVersion.major ||
          typeof initialized.gameReady !== "boolean" ||
          !Array.isArray(initialized.capabilities)) {
        throw new ProtocolError("invalid-initialize", "The game returned an invalid initialization response.");
      }
      client.capabilities = initialized.capabilities;
      onLog(
        `Initialize completed for instance ${initialized.gameInstanceId}; gameReady=${initialized.gameReady}; protocol=${initialized.protocolVersion.major}.${initialized.protocolVersion.minor}; capabilities=${initialized.capabilities.join(", ")}.`,
      );
      return client;
    } catch (error) {
      client.close();
      throw error;
    }
  }

  get isOpen(): boolean { return this.socket?.readyState === WebSocket.OPEN; }
  get closeDetails(): string { return this.closeDescription; }

  onNotification(handler: (method: string, params: unknown) => void): void {
    this.notificationHandler = handler;
    for (const notification of this.pendingNotifications.splice(0)) {
      handler(notification.method, notification.params);
    }
  }

  async request<T>(method: string, params?: unknown): Promise<T> {
    const socket = this.socket;
    if (!socket || socket.readyState !== WebSocket.OPEN) throw new Error("The NullByte integration is not connected.");
    const requestId = randomUUID();
    const envelope = createRequest(requestId, method, params);
    return new Promise<T>((resolve, reject) => {
      const timeout = setTimeout(() => {
        this.pending.delete(requestId);
        reject(new Error(`NullByte request '${method}' timed out.`));
      }, this.requestTimeoutMs);
      this.pending.set(requestId, { resolve: value => resolve(value as T), reject, timeout });
      try {
        socket.send(JSON.stringify(envelope), error => {
          if (!error) return;
          const pending = this.pending.get(requestId);
          if (!pending) return;
          clearTimeout(pending.timeout);
          this.pending.delete(requestId);
          pending.reject(error);
        });
      } catch (error) {
        clearTimeout(timeout);
        this.pending.delete(requestId);
        reject(error instanceof Error ? error : new Error(String(error)));
      }
    });
  }

  close(): void {
    const socket = this.socket;
    if (socket && socket.readyState !== WebSocket.CLOSED) {
      socket.close();
      if (socket.readyState === WebSocket.CONNECTING) socket.terminate();
    }
  }

  private async open(): Promise<void> {
    const socket = new WebSocket(this.discovery.endpoint, {
      headers: { Authorization: `Bearer ${this.discovery.token}` },
      handshakeTimeout: 5000,
      maxPayload: 1024 * 1024,
    });
    this.socket = socket;
    socket.on("message", data => this.handleMessage(data.toString()));
    socket.on("close", (code, reason) => {
      this.handleClose(new Error(
        `WebSocket closed (code=${code}, reason='${reason.toString("utf8")}').`,
      ));
    });
    socket.on("error", error => {
      if (socket.readyState === WebSocket.CONNECTING) this.handleClose(error);
    });

    await new Promise<void>((resolve, reject) => {
      const onOpen = () => { cleanup(); resolve(); };
      const onError = (error: Error) => { cleanup(); reject(error); };
      const cleanup = () => {
        socket.off("open", onOpen);
        socket.off("error", onError);
      };
      socket.once("open", onOpen);
      socket.once("error", onError);
    });
  }

  private handleMessage(message: string): void {
    let response;
    try {
      response = parseServerMessage(message);
    } catch (error) {
      this.failAll(error instanceof Error ? error : new Error(String(error)));
      this.close();
      return;
    }
    if ("method" in response) {
      if (this.notificationHandler) this.notificationHandler(response.method, response.params);
      else this.pendingNotifications.push({ method: response.method, params: response.params });
      return;
    }
    const pending = this.pending.get(response.requestId);
    if (!pending) return;
    clearTimeout(pending.timeout);
    this.pending.delete(response.requestId);
    if (response.error) pending.reject(new ProtocolError(response.error.code, response.error.message));
    else pending.resolve(response.result);
  }

  private handleClose(reason?: Error): void {
    this.closeDescription = reason?.message ?? "WebSocket closed without additional details";
    this.failAll(reason ?? new Error("The NullByte integration connection closed."));
    this.closedResolve();
  }

  private failAll(error: Error): void {
    for (const [id, pending] of this.pending) {
      clearTimeout(pending.timeout);
      pending.reject(error);
      this.pending.delete(id);
    }
  }
}

export interface InitializationResult {
  protocolId: string;
  protocolVersion: { major: number; minor: number };
  gameInstanceId: string;
  gameReady: boolean;
  capabilities: string[];
}

export type ConnectionState = "stopped" | "discovering" | "connecting" | "connected" | "waiting";

export class IntegrationController {
  private running = false;
  private client?: ExternalIntegrationClient;
  private currentInstanceId?: string;
  private notificationHandler?: (method: string, params: unknown) => void;
  private readonly connectionWaiters = new Set<{
    resolve: () => void;
    reject: (error: Error) => void;
    timeout: ReturnType<typeof setTimeout>;
  }>();

  constructor(
    private readonly onState: (state: ConnectionState, detail?: string) => void,
    private readonly onLog: (message: string) => void,
    private readonly pollIntervalMs: number,
    private readonly requestTimeoutMs: number,
  ) {}

  get connected(): boolean { return this.client?.isOpen === true; }
  get activeClient(): ExternalIntegrationClient | undefined { return this.client; }

  waitForConnected(): Promise<void> {
    if (this.connected) return Promise.resolve();
    if (!this.running) {
      return Promise.reject(new Error("The NullByte connection controller is not running."));
    }

    return new Promise<void>((resolve, reject) => {
      const waiter = {
        resolve,
        reject,
        timeout: setTimeout(() => {
          this.connectionWaiters.delete(waiter);
          reject(new Error("Timed out waiting for the NullByte integration connection."));
        }, this.requestTimeoutMs),
      };
      this.connectionWaiters.add(waiter);

      // Close the small race between the initial connected check and waiter registration.
      if (this.connected) {
        this.connectionWaiters.delete(waiter);
        clearTimeout(waiter.timeout);
        resolve();
      } else if (!this.running) {
        this.connectionWaiters.delete(waiter);
        clearTimeout(waiter.timeout);
        reject(new Error("The NullByte connection controller stopped before connecting."));
      }
    });
  }

  describeConnection(): string {
    if (!this.client) return `client=none; instance=${this.currentInstanceId ?? "none"}`;
    return `client=present; websocketOpen=${this.client.isOpen}; instance=${this.currentInstanceId ?? "none"}; close=${this.client.closeDetails}`;
  }

  onNotification(handler: (method: string, params: unknown) => void): void {
    this.notificationHandler = handler;
    this.client?.onNotification(handler);
  }

  start(): void {
    if (this.running) return;
    this.running = true;
    this.onLog("Connection controller started; beginning discovery.");
    this.publishState("discovering");
    void this.runLoop();
  }

  stop(): void {
    this.running = false;
    this.onLog(`Stopping connection controller; ${this.describeConnection()}.`);
    this.client?.close();
    this.client = undefined;
    this.currentInstanceId = undefined;
    this.onLog("Active integration client cleared by stop.");
    this.publishState("stopped");
  }

  async reconnect(): Promise<void> {
    this.client?.close();
    this.client = undefined;
    this.currentInstanceId = undefined;
    if (!this.running) this.start();
  }

  private publishState(state: ConnectionState, detail?: string): void {
    this.onState(state, detail);
    if (state === "connected" && this.connected) {
      for (const waiter of this.connectionWaiters) {
        clearTimeout(waiter.timeout);
        waiter.resolve();
      }
      this.connectionWaiters.clear();
    } else if (state === "stopped") {
      for (const waiter of this.connectionWaiters) {
        clearTimeout(waiter.timeout);
        waiter.reject(new Error("The NullByte connection controller stopped before connecting."));
      }
      this.connectionWaiters.clear();
    }
  }

  private async runLoop(): Promise<void> {
    let retryDelay = 1000;
    while (this.running) {
      try {
        const discovery = await readDiscoveryDocument();
        if (!discovery) {
          this.publishState("discovering", "Waiting for the game integration to start.");
          await delay(this.pollIntervalMs);
          continue;
        }

        if (this.client?.isOpen && this.currentInstanceId === discovery.instanceId) {
          await Promise.race([this.client.closed, delay(this.pollIntervalMs)]);
          continue;
        }

        this.client?.close();
        if (this.client) this.onLog("Previous integration client closed before connecting to the discovered instance.");
        this.client = undefined;
        this.currentInstanceId = undefined;
        this.onLog(`Active integration client cleared; connecting to instance ${discovery.instanceId}.`);
        this.publishState("connecting");
        const client = await ExternalIntegrationClient.connect(discovery, this.requestTimeoutMs, this.onLog);
        if (!this.running) {
          client.close();
          break;
        }
        if (!client.isOpen) {
          this.onLog(`Warning: initialize completed but the WebSocket is already closed; ${client.closeDetails}.`);
        }
        this.client = client;
        if (this.notificationHandler) client.onNotification(this.notificationHandler);
        this.currentInstanceId = discovery.instanceId;
        retryDelay = 1000;
        this.onLog(`Client assigned after initialize; ${this.describeConnection()}.`);
        this.publishState("connected", client.discovery.instanceId);
        await client.closed;
        this.onLog(`WebSocket close observed for instance ${discovery.instanceId}; reason: ${client.closeDetails}; ${this.describeConnection()}.`);
        if (this.client === client) {
          this.client = undefined;
          this.currentInstanceId = undefined;
          this.onLog("Active integration client cleared after WebSocket close.");
        }
        if (this.running) {
          this.publishState("waiting", "The game integration disconnected; reconnecting.");
          await delay(retryDelay);
          retryDelay = Math.min(retryDelay * 2, 15000);
        }
      } catch (error) {
        if (!this.running) break;
        this.onLog(`Connection attempt failed: ${error instanceof Error ? error.message : String(error)}`);
        this.publishState("waiting", "Waiting to reconnect to the game.");
        await delay(retryDelay);
        retryDelay = Math.min(retryDelay * 2, 15000);
      }
    }
    this.publishState("stopped");
  }
}

function delay(milliseconds: number): Promise<void> {
  return new Promise(resolve => setTimeout(resolve, milliseconds));
}
