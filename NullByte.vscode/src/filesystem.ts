import * as vscode from "vscode";
import { IntegrationController } from "./connection";
import { isMissingPathError, ProtocolError } from "./protocol";

interface FileResult { serverId: string; hostname: string; path: string; content: string; modifiedAt: string; }
interface DirectoryResult { serverId: string; directory: string; entries: { name: string; isDirectory: boolean }[]; }
interface IntegrationServer { serverId: string; hostname: string; isCurrent: boolean; }
interface ServerListResult { servers: IntegrationServer[]; }
interface CachedFile { modifiedAt: string; size: number; }
interface ServerPath { server: IntegrationServer; gamePath: string; }

const rootUri = vscode.Uri.from({ scheme: "nullbyte", path: "/" });

export class GameFileSystemProvider implements vscode.FileSystemProvider {
  private readonly emitter = new vscode.EventEmitter<vscode.FileChangeEvent[]>();
  readonly onDidChangeFile = this.emitter.event;
  private readonly metadata = new Map<string, CachedFile>();
  private readonly serversByHostname = new Map<string, IntegrationServer>();
  private readonly hostnamesById = new Map<string, string>();

  constructor(
    private readonly connection: IntegrationController,
    private readonly log: (message: string) => void,
  ) {}

  watch(): vscode.Disposable { return new vscode.Disposable(() => undefined); }

  async ensureWorkspaceFolder(): Promise<void> {
    const folders = vscode.workspace.workspaceFolders ?? [];
    if (folders.length === 1 &&
        folders[0].uri.scheme === "nullbyte" &&
        !folders[0].uri.authority &&
        folders[0].uri.path === "/" &&
        folders[0].name === "NullByte") return;

    // NullByte is an external-editor workspace, not an additional folder in
    // whichever project happened to be open when the user connected.
    await new Promise<void>((resolve, reject) => {
      const subscription = vscode.workspace.onDidChangeWorkspaceFolders(() => {
        subscription.dispose();
        resolve();
      });
      const replaced = vscode.workspace.updateWorkspaceFolders(
        0,
        folders.length,
        { uri: rootUri, name: "NullByte" },
      );
      if (!replaced) {
        subscription.dispose();
        reject(new Error("VS Code could not replace the current workspace with NullByte."));
      }
    });
    this.log("Replaced the current VS Code workspace with the NullByte workspace.");
  }

  getServerId(uri: vscode.Uri): string | undefined {
    return this.resolveServerPath(uri)?.server.serverId;
  }

  getServerHostname(serverId: string): string | undefined {
    return this.hostnamesById.get(serverId);
  }

  getGamePath(uri: vscode.Uri): string | undefined {
    const resolved = this.resolveServerPath(uri);
    return resolved?.gamePath;
  }

  handleNotification(method: string, params: unknown): void {
    if (method === "workspace.reset") {
      this.log("Game session changed; refreshing the NullByte workspace.");
      void this.refreshAll();
      return;
    }
    if (method !== "files.changed" || !isRecord(params) ||
        typeof params.serverId !== "string" || typeof params.path !== "string") return;

    const hostname = this.hostnamesById.get(params.serverId);
    if (!hostname) {
      this.log(`Received a file change for an unknown server (${params.serverId}); refreshing server list.`);
      void this.refreshAll();
      return;
    }

    const gamePath = params.path.replace(/^\/+/, "");
    const uri = vscode.Uri.from({ scheme: "nullbyte", path: `/${hostname}/${gamePath}` });
    const kind = typeof params.kind === "string" ? params.kind.toLowerCase() : "changed";
    const type = kind === "created" ? vscode.FileChangeType.Created
      : kind === "deleted" ? vscode.FileChangeType.Deleted
        : vscode.FileChangeType.Changed;
    // VS Code checks stat metadata after a file-change event. Invalidate the cached
    // mtime/size for every change so it sees the new version and rereads clean documents.
    this.metadata.delete(uri.toString());

    const changedUris = new Map<string, vscode.Uri>();
    changedUris.set(uri.toString(), uri);

    // A document opened before the multi-server workspace migration can retain
    // its previous URI (server ID as authority). Notify that exact URI too.
    for (const document of vscode.workspace.textDocuments) {
      if (document.uri.scheme !== "nullbyte" ||
          this.getServerId(document.uri) !== params.serverId ||
          this.getGamePath(document.uri) !== gamePath) continue;
      changedUris.set(document.uri.toString(), document.uri);
      this.log(`Matched open document URI '${document.uri.toString()}'.`);
    }

    const changes: vscode.FileChangeEvent[] = [];
    for (const changedUri of changedUris.values()) {
      this.metadata.delete(changedUri.toString());
      changes.push({ type, uri: changedUri });
      const parentPath = changedUri.path.slice(0, changedUri.path.lastIndexOf("/")) || `/${hostname}`;
      const parent = vscode.Uri.from({
        scheme: "nullbyte",
        authority: changedUri.authority,
        path: parentPath,
      });
      changes.push({ type: vscode.FileChangeType.Changed, uri: parent });
    }

    this.log(`Game event: ${kind} ${params.isDirectory === true ? "directory" : "file"} '${hostname}:${gamePath}', notifying ${changedUris.size} URI(s).`);
    this.emitter.fire(changes);


  }

  async refreshAll(): Promise<void> {
    const folders = (vscode.workspace.workspaceFolders ?? [])
      .filter(folder => folder.uri.scheme === "nullbyte" &&
        !folder.uri.authority && folder.uri.path === "/");
    if (folders.length === 0) return;

    const changes = new Map<string, vscode.FileChangeEvent>();
    const addChanged = (uri: vscode.Uri): void => {
      changes.set(uri.toString(), { type: vscode.FileChangeType.Changed, uri });
    };

    for (const folder of folders) {
      this.log(`Refreshing NullByte Explorer namespace '${folder.name}'.`);
      try {
        const entries = await this.readDirectory(folder.uri);
        addChanged(folder.uri);

        for (const [hostname, type] of entries) {
          if (type === vscode.FileType.Directory) {
            addChanged(vscode.Uri.joinPath(folder.uri, hostname));
          }
        }

        for (const document of vscode.workspace.textDocuments) {
          if (document.uri.scheme === "nullbyte" && this.getServerId(document.uri)) {
            addChanged(document.uri);
          }
        }
      } catch (error) {
        this.log(`Explorer refresh failed for '${folder.name}': ${errorMessage(error)}`);
      }
    }

    if (changes.size === 0) return;
    this.emitter.fire([...changes.values()]);
    this.log(`Refreshing VS Code Explorer (${changes.size} resources).`);

    try {
      await vscode.commands.executeCommand("workbench.files.action.refreshFilesExplorer");
    } catch (error) {
      this.log(`VS Code Explorer refresh command failed: ${errorMessage(error)}`);
    }
  }

  async stat(uri: vscode.Uri): Promise<vscode.FileStat> {
    this.ensureNamespace(uri);
    if ((uri.path === "/" || uri.path === "") && !uri.authority) return this.directoryStat();

    const resolved = this.resolveServerPath(uri);
    if (!resolved) throw vscode.FileSystemError.FileNotFound(uri);
    if (resolved.gamePath === "") return this.directoryStat();

    const cached = this.metadata.get(uri.toString());
    if (cached) return this.fileStat(cached);
    try {
      const file = await this.readRemoteFile(uri);
      return this.fileStat(this.metadata.get(uri.toString()) ?? {
        modifiedAt: file.modifiedAt, size: Buffer.byteLength(file.content, "utf8"),
      });
    } catch (error) {
      if (!(error instanceof vscode.FileSystemError) || error.code !== "FileNotFound") throw error;
      const listing = await this.listRemoteDirectory(uri);
      if (listing) return this.directoryStat();
      throw vscode.FileSystemError.FileNotFound(uri);
    }
  }

  async readDirectory(uri: vscode.Uri): Promise<[string, vscode.FileType][]> {
    this.ensureNamespace(uri);
    if ((uri.path === "/" || uri.path === "") && !uri.authority) {
      try {
        if (!this.connection.connected) {
          this.log("Waiting for the integration connection before listing discovered game servers.");
          await this.connection.waitForConnected();
        }
        this.log(`Listing discovered game servers; ${this.connection.describeConnection()}.`);
        const result = await this.request<ServerListResult>("servers.list", {});
        this.updateServers(result.servers);
        const entries = result.servers.map(server =>
          [server.hostname, vscode.FileType.Directory] as [string, vscode.FileType]);
        const names = entries.map(([name]) => name).join(", ") || "(no discovered servers)";
        this.log(`Server listing returned ${entries.length} entr${entries.length === 1 ? "y" : "ies"}: ${names}`);
        return entries;
      } catch (error) {
        this.log(`Server listing failed: ${errorMessage(error)}`);
        throw error;
      }
    }

    const resolved = this.resolveServerPath(uri);
    if (!resolved) throw vscode.FileSystemError.FileNotFound(uri);
    const directory = resolved.gamePath;
    this.log(`Listing game directory '${directory || "/"}' on ${resolved.server.hostname} (${resolved.server.serverId}).`);
    try {
      const listing = await this.listServerDirectory(resolved.server.serverId, directory);
      const entries = listing.entries.map(entry => [
        entry.name,
        entry.isDirectory ? vscode.FileType.Directory : vscode.FileType.File,
      ] as [string, vscode.FileType]);
      const names = entries.map(([name]) => name).join(", ") || "(empty)";
      this.log(`Directory '${resolved.server.hostname}:${directory ? `/${directory}` : "/"}' returned ${entries.length} entr${entries.length === 1 ? "y" : "ies"}: ${names}`);
      return entries;
    } catch (error) {
      this.log(`Directory listing failed for '${resolved.server.hostname}:${directory || "/"}': ${errorMessage(error)}`);
      if (error instanceof ProtocolError && error.code === "directory-not-found") {
        throw vscode.FileSystemError.FileNotFound(uri);
      }
      throw error;
    }
  }

  async readFile(uri: vscode.Uri): Promise<Uint8Array> {
    const file = await this.readRemoteFile(uri);
    this.metadata.set(uri.toString(), { modifiedAt: file.modifiedAt, size: Buffer.byteLength(file.content, "utf8") });
    return Buffer.from(file.content, "utf8");
  }

  async writeFile(uri: vscode.Uri, content: Uint8Array, options: { create: boolean; overwrite: boolean }): Promise<void> {
    const resolved = this.resolveServerPath(uri);
    if (!resolved || !resolved.gamePath) throw vscode.FileSystemError.FileNotFound(uri);
    const key = uri.toString();
    let cached = this.metadata.get(key);
    if (!cached) {
      try {
        await this.readFile(uri);
        cached = this.metadata.get(key);
      } catch (error) {
        if (!options.create) throw vscode.FileSystemError.FileNotFound(uri);
        if (error instanceof ProtocolError && error.code !== "file-not-found") throw error;
      }
    }
    const mustNotExist = cached === undefined;
    if (mustNotExist && !options.create) throw vscode.FileSystemError.FileNotFound(uri);
    if (!mustNotExist && !options.overwrite) throw vscode.FileSystemError.FileExists(uri);

    const result = await this.request<FileResult>("files.write", {
      serverId: resolved.server.serverId,
      path: resolved.gamePath,
      content: Buffer.from(content).toString("utf8"),
      expectedModifiedAt: cached?.modifiedAt ?? null,
      mustNotExist,
    });
    this.metadata.set(key, { modifiedAt: result.modifiedAt, size: Buffer.byteLength(result.content, "utf8") });
    this.log(`Saved game file '${resolved.server.hostname}:${resolved.gamePath}'.`);
    this.emitter.fire([{ type: vscode.FileChangeType.Changed, uri }]);
  }

  async createDirectory(uri: vscode.Uri): Promise<void> {
    const resolved = this.resolveServerPath(uri);
    if (!resolved || !resolved.gamePath) throw vscode.FileSystemError.NoPermissions("The server root cannot be created.");
    this.log(`Creating game directory '${resolved.server.hostname}:${resolved.gamePath}' (files.createDirectory).`);
    await this.request("files.createDirectory", {
      serverId: resolved.server.serverId,
      path: resolved.gamePath,
    });
    this.metadata.delete(uri.toString());
    this.emitter.fire([
      { type: vscode.FileChangeType.Created, uri },
      { type: vscode.FileChangeType.Changed, uri: vscode.Uri.joinPath(uri, "..") },
    ]);
    this.log(`Created game directory '${resolved.server.hostname}:${resolved.gamePath}'.`);
  }

  async delete(uri: vscode.Uri, options: { recursive: boolean }): Promise<void> {
    const resolved = this.resolveServerPath(uri);
    if (!resolved || !resolved.gamePath) throw vscode.FileSystemError.NoPermissions("The server root cannot be deleted.");
    await this.request("files.delete", {
      serverId: resolved.server.serverId,
      path: resolved.gamePath,
      recursive: options.recursive,
    });
    this.metadata.delete(uri.toString());
    this.emitter.fire([
      { type: vscode.FileChangeType.Deleted, uri },
      { type: vscode.FileChangeType.Changed, uri: vscode.Uri.joinPath(uri, "..") },
    ]);
    this.log(`Deleted game path '${resolved.server.hostname}:${resolved.gamePath}'.`);
  }

  async rename(
    oldUri: vscode.Uri,
    newUri: vscode.Uri,
    _options: { overwrite: boolean },
  ): Promise<void> {
    const source = this.resolveServerPath(oldUri);
    const destination = this.resolveServerPath(newUri);
    if (!source || !source.gamePath || !destination || !destination.gamePath) {
      throw vscode.FileSystemError.NoPermissions("The server root cannot be moved or replaced.");
    }
    if (source.server.serverId !== destination.server.serverId) {
      throw vscode.FileSystemError.Unavailable("Moving files between game servers is not supported.");
    }
    if (oldUri.toString() === newUri.toString()) return;

    // The game filesystem never replaces existing paths. VS Code's overwrite flag does
    // not weaken that invariant; the server returns a destination conflict when needed.
    await this.request("files.rename", {
      serverId: source.server.serverId,
      path: source.gamePath,
      destinationPath: destination.gamePath,
    });
    this.metadata.delete(oldUri.toString());
    this.metadata.delete(newUri.toString());
    this.emitter.fire([
      { type: vscode.FileChangeType.Deleted, uri: oldUri },
      { type: vscode.FileChangeType.Created, uri: newUri },
      { type: vscode.FileChangeType.Changed, uri: vscode.Uri.joinPath(oldUri, "..") },
      { type: vscode.FileChangeType.Changed, uri: vscode.Uri.joinPath(newUri, "..") },
    ]);
    this.log(`Moved game path '${source.server.hostname}:${source.gamePath}' to '${destination.gamePath}'.`);
  }

  private async readRemoteFile(uri: vscode.Uri): Promise<FileResult> {
    const resolved = this.resolveServerPath(uri);
    if (!resolved || !resolved.gamePath) throw vscode.FileSystemError.FileNotFound(uri);
    return this.request<FileResult>("files.read", {
      serverId: resolved.server.serverId,
      path: resolved.gamePath,
    });
  }

  private async listRemoteDirectory(uri: vscode.Uri): Promise<DirectoryResult> {
    const resolved = this.resolveServerPath(uri);
    if (!resolved) throw vscode.FileSystemError.FileNotFound(uri);
    return this.listServerDirectory(resolved.server.serverId, resolved.gamePath);
  }

  private async listServerDirectory(serverId: string, directory: string): Promise<DirectoryResult> {
    return this.request<DirectoryResult>("files.list", { serverId, directory });
  }

  private resolveServerPath(uri: vscode.Uri): ServerPath | undefined {
    this.ensureNamespace(uri);
    if (uri.authority) {
      // Keep already-open documents from the previous single-server URI layout usable.
      const hostname = this.hostnamesById.get(uri.authority);
      const server = hostname
        ? this.serversByHostname.get(hostname.toLocaleLowerCase("en-US"))
        : undefined;
      return server
        ? { server, gamePath: uri.path.replace(/^\/+/, "") }
        : undefined;
    }

    const segments = uri.path.split("/").filter(Boolean);
    if (segments.length === 0) return undefined;

    // Version 0.8 used nullbyte:/NullByte/{hostname}/{path}.
    // Keep already-open documents from that layout working after migration.
    const legacyRoot = segments[0].toLocaleLowerCase("en-US") === "nullbyte";
    const hostnameIndex = legacyRoot ? 1 : 0;
    if (segments.length <= hostnameIndex) return undefined;

    const server = this.serversByHostname.get(
      segments[hostnameIndex].toLocaleLowerCase("en-US"));
    if (!server) return undefined;
    return { server, gamePath: segments.slice(hostnameIndex + 1).join("/") };
  }

  private updateServers(servers: IntegrationServer[]): void {
    this.serversByHostname.clear();
    this.hostnamesById.clear();
    for (const server of servers) {
      this.serversByHostname.set(server.hostname.toLocaleLowerCase("en-US"), server);
      this.hostnamesById.set(server.serverId, server.hostname);
    }
  }

  private async request<T>(method: string, params: unknown): Promise<T> {
    const client = this.connection.activeClient;
    if (!client?.isOpen) {
      this.log(`Cannot send '${method}': active client unavailable; ${this.connection.describeConnection()}.`);
      throw vscode.FileSystemError.Unavailable("NullByte is not connected.");
    }
    this.log(`Sending '${method}' over active integration client.`);
    try {
      return await client.request<T>(method, params);
    } catch (error) {
      if (error instanceof ProtocolError &&
          ["files.createDirectory", "files.delete", "files.rename"].includes(method)) {
        this.log(`Protocol request '${method}' failed: [${error.code}] ${error.message}`);
      }
      if (error instanceof ProtocolError && error.code === "file-changed") {
        throw vscode.FileSystemError.Unavailable("This file changed in the game. Reload it before saving.");
      }
      if (isMissingPathError(error)) throw vscode.FileSystemError.FileNotFound();
      if (error instanceof ProtocolError &&
          ["file-already-exists", "directory-already-exists", "destination-already-exists"].includes(error.code)) {
        throw vscode.FileSystemError.FileExists();
      }
      if (error instanceof ProtocolError && error.code === "directory-not-empty") {
        throw vscode.FileSystemError.NoPermissions(error.message);
      }
      if (error instanceof ProtocolError &&
          ["invalid-file-path", "root-directory-forbidden", "move-into-self", "path-is-file", "file-system-conflict"].includes(error.code)) {
        throw vscode.FileSystemError.NoPermissions(error.message);
      }
      throw error;
    }
  }

  private ensureNamespace(uri: vscode.Uri): void {
    if (uri.scheme !== "nullbyte") {
      throw vscode.FileSystemError.Unavailable("This is not a NullByte game workspace URI.");
    }
  }

  private directoryStat(): vscode.FileStat {
    const now = Date.now();
    return { type: vscode.FileType.Directory, ctime: now, mtime: now, size: 0 };
  }

  private fileStat(file: CachedFile): vscode.FileStat {
    const modified = Date.parse(file.modifiedAt);
    const time = Number.isFinite(modified) ? modified : Date.now();
    return { type: vscode.FileType.File, ctime: time, mtime: time, size: file.size };
  }
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : String(error);
}
