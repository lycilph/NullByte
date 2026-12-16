import * as vscode from "vscode";
import { IntegrationController } from "./connection";
import { ProtocolError } from "./protocol";

interface FileResult { serverId: string; hostname: string; path: string; content: string; modifiedAt: string; }
interface DirectoryResult { serverId: string; directory: string; entries: { name: string; isDirectory: boolean }[]; }
interface CachedFile { modifiedAt: string; size: number; }

export class GameFileSystemProvider implements vscode.FileSystemProvider {
  private readonly emitter = new vscode.EventEmitter<vscode.FileChangeEvent[]>();
  readonly onDidChangeFile = this.emitter.event;
  private readonly metadata = new Map<string, CachedFile>();

  constructor(private readonly connection: IntegrationController) {}
  watch(): vscode.Disposable { return new vscode.Disposable(() => undefined); }

  async stat(uri: vscode.Uri): Promise<vscode.FileStat> {
    this.ensureServer(uri);
    if (uri.path === "/" || uri.path === "") return this.directoryStat();
    const cached = this.metadata.get(uri.toString());
    if (cached) return this.fileStat(cached);
    try {
      const file = await this.readRemoteFile(uri);
      return this.fileStat(this.metadata.get(uri.toString()) ?? {
        modifiedAt: file.modifiedAt, size: Buffer.byteLength(file.content, "utf8"),
      });
    } catch {
      const listing = await this.listRemoteDirectory(uri);
      if (listing) return this.directoryStat();
      throw vscode.FileSystemError.FileNotFound(uri);
    }
  }

  async readDirectory(uri: vscode.Uri): Promise<[string, vscode.FileType][]> {
    const listing = await this.listRemoteDirectory(uri);
    if (!listing) throw vscode.FileSystemError.FileNotFound(uri);
    return listing.entries.map(entry => [entry.name, entry.isDirectory ? vscode.FileType.Directory : vscode.FileType.File]);
  }

  async readFile(uri: vscode.Uri): Promise<Uint8Array> {
    const file = await this.readRemoteFile(uri);
    this.metadata.set(uri.toString(), { modifiedAt: file.modifiedAt, size: Buffer.byteLength(file.content, "utf8") });
    return Buffer.from(file.content, "utf8");
  }

  async writeFile(uri: vscode.Uri, content: Uint8Array, options: { create: boolean; overwrite: boolean }): Promise<void> {
    this.ensureServer(uri);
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
      serverId: uri.authority, path: uri.path.replace(/^\//, ""),
      content: Buffer.from(content).toString("utf8"),
      expectedModifiedAt: cached?.modifiedAt ?? null, mustNotExist,
    });
    this.metadata.set(key, { modifiedAt: result.modifiedAt, size: Buffer.byteLength(result.content, "utf8") });
    this.emitter.fire([{ type: vscode.FileChangeType.Changed, uri }]);
  }

  createDirectory(): void { throw vscode.FileSystemError.NoPermissions("Game directories are managed by the game."); }
  delete(): void { throw vscode.FileSystemError.NoPermissions("Deleting game files is not supported by this integration."); }
  rename(): void { throw vscode.FileSystemError.NoPermissions("Renaming game files is not supported by this integration."); }

  private async readRemoteFile(uri: vscode.Uri): Promise<FileResult> {
    this.ensureServer(uri);
    return this.request<FileResult>("files.read", { serverId: uri.authority, path: uri.path.replace(/^\//, "") });
  }

  private async listRemoteDirectory(uri: vscode.Uri): Promise<DirectoryResult | undefined> {
    this.ensureServer(uri);
    try {
      return await this.request<DirectoryResult>("files.list", {
        serverId: uri.authority, directory: uri.path.replace(/^\//, ""),
      });
    } catch { return undefined; }
  }

  private async request<T>(method: string, params: unknown): Promise<T> {
    const client = this.connection.activeClient;
    if (!client?.isOpen) throw vscode.FileSystemError.Unavailable("NullByte is not connected.");
    try {
      return await client.request<T>(method, params);
    } catch (error) {
      if (error instanceof ProtocolError && error.code === "file-changed") {
        throw vscode.FileSystemError.Unavailable("This file changed in the game. Reload it before saving.");
      }
      if (error instanceof ProtocolError && error.code === "file-not-found") throw vscode.FileSystemError.FileNotFound();
      throw error;
    }
  }

  private ensureServer(uri: vscode.Uri): void {
    if (!uri.authority || uri.scheme !== "nullbyte") throw vscode.FileSystemError.Unavailable("This is not a NullByte game file.");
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
