const assert = require("node:assert/strict");
const vscode = require("vscode");
const { GameFileSystemProvider } = require("../../out/filesystem");
const { ProtocolError } = require("../../out/protocol");

class FakeGame {
  constructor() {
    this.revision = 0;
    this.servers = [
      { serverId: "home-id", hostname: "home", isCurrent: true },
      { serverId: "ironworks-id", hostname: "ironworks", isCurrent: false },
    ];
    this.directories = new Map([
      ["home-id", new Set([""])],
      ["ironworks-id", new Set([""])],
    ]);
    this.files = new Map([
      ["home-id", new Map([["main.cx", this.file("home script")]])],
      ["ironworks-id", new Map([["test.cx", this.file("ironworks script")]])],
    ]);
    this.requests = [];
    this.client = { isOpen: true, request: (method, params) => this.request(method, params) };
    this.provider = new GameFileSystemProvider({ activeClient: this.client }, () => undefined);
  }

  file(content) {
    return { content, modifiedAt: new Date(Date.UTC(2026, 0, 1, 0, 0, this.revision++)).toISOString() };
  }

  async initialize() {
    await this.provider.readDirectory(vscode.Uri.from({ scheme: "nullbyte", path: "/" }));
  }

  async request(method, params) {
    this.requests.push({ method, params });
    if (method === "servers.list") return { servers: this.servers };
    const directories = this.directories.get(params.serverId);
    const files = this.files.get(params.serverId);
    if (!directories || !files) throw new ProtocolError("server-not-found", "Unknown server.");

    switch (method) {
      case "files.list": {
        const directory = normalize(params.directory);
        if (!directories.has(directory)) throw new ProtocolError("directory-not-found", "Directory not found.");
        const prefix = directory ? directory + "/" : "";
        const names = new Map();
        for (const candidate of directories) {
          if (!candidate.startsWith(prefix) || candidate === directory) continue;
          const name = candidate.slice(prefix.length);
          if (name && !name.includes("/")) names.set(name, true);
        }
        for (const candidate of files.keys()) {
          if (!candidate.startsWith(prefix)) continue;
          const name = candidate.slice(prefix.length);
          if (name && !name.includes("/")) names.set(name, false);
        }
        return { serverId: params.serverId, directory, entries: [...names].map(([name, isDirectory]) => ({ name, isDirectory })) };
      }
      case "files.read": {
        const file = files.get(normalize(params.path));
        if (!file) throw new ProtocolError("file-not-found", "File not found.");
        return { serverId: params.serverId, hostname: hostname(this.servers, params.serverId), path: params.path, ...file };
      }
      case "files.write": {
        const target = normalize(params.path);
        const existing = files.get(target);
        if (params.mustNotExist && existing) throw new ProtocolError("file-already-exists", "File exists.");
        if (!params.mustNotExist && (!existing || existing.modifiedAt !== params.expectedModifiedAt)) {
          throw new ProtocolError("file-changed", "File changed.");
        }
        if (!directories.has(parent(target))) throw new ProtocolError("directory-not-found", "Directory not found.");
        const file = this.file(params.content);
        files.set(target, file);
        return { serverId: params.serverId, hostname: hostname(this.servers, params.serverId), path: target, ...file };
      }
      case "files.createDirectory": {
        const target = normalize(params.path);
        if (directories.has(target) || files.has(target)) throw new ProtocolError("directory-already-exists", "Path exists.");
        if (!directories.has(parent(target))) throw new ProtocolError("directory-not-found", "Parent not found.");
        directories.add(target);
        return {};
      }
      case "files.delete": {
        const target = normalize(params.path);
        if (files.has(target)) { files.delete(target); return {}; }
        if (!target || !directories.has(target)) throw new ProtocolError("file-not-found", "Path not found.");
        const prefix = target + "/";
        const nestedFiles = [...files.keys()].filter(value => value.startsWith(prefix));
        const nestedDirs = [...directories].filter(value => value.startsWith(prefix));
        if (!params.recursive && (nestedFiles.length || nestedDirs.length)) {
          throw new ProtocolError("directory-not-empty", "Directory not empty.");
        }
        for (const value of nestedFiles) files.delete(value);
        for (const value of nestedDirs) directories.delete(value);
        directories.delete(target);
        return {};
      }
      case "files.rename": {
        const source = normalize(params.path);
        const target = normalize(params.destinationPath);
        if (files.has(target) || directories.has(target)) throw new ProtocolError("destination-already-exists", "Destination exists.");
        if (!directories.has(parent(target))) throw new ProtocolError("directory-not-found", "Destination parent not found.");
        if (files.has(source)) {
          const value = files.get(source);
          files.delete(source);
          files.set(target, value);
          return {};
        }
        if (!source || !directories.has(source)) throw new ProtocolError("file-not-found", "Source not found.");
        const prefix = source + "/";
        for (const value of [...directories]) {
          if (value === source || value.startsWith(prefix)) {
            directories.add(target + value.slice(source.length));
            directories.delete(value);
          }
        }
        for (const [value, file] of [...files]) {
          if (value.startsWith(prefix)) {
            files.set(target + value.slice(source.length), file);
            files.delete(value);
          }
        }
        directories.delete(source);
        return {};
      }
      default: throw new Error("Unexpected fake protocol method: " + method);
    }
  }
}

function normalize(value) { return String(value || "").replace(/^\/+|\/+$/g, ""); }
function parent(value) { const index = value.lastIndexOf("/"); return index < 0 ? "" : value.slice(0, index); }
function hostname(servers, id) { return servers.find(server => server.serverId === id)?.hostname || "unknown"; }
function uri(path) { return vscode.Uri.from({ scheme: "nullbyte", path }); }

exports.run = async function run() {
  const game = new FakeGame();
  await game.initialize();

  const root = await game.provider.readDirectory(uri("/"));
  assert.deepEqual(root.map(item => item[0]).sort(), ["home", "ironworks"]);
  assert.equal(game.provider.getServerId(uri("/ironworks")), "ironworks-id");
  assert.equal(game.provider.getGamePath(uri("/ironworks/test.cx")), "test.cx");
  assert.equal(game.provider.getServerId(vscode.Uri.from({
    scheme: "nullbyte", authority: "home-id", path: "/main.cx",
  })), "home-id");
  assert.equal(game.provider.getGamePath(uri("/NullByte/ironworks/test.cx")), "test.cx");

  await assert.rejects(
    () => game.provider.createDirectory(uri("/")),
    error => error instanceof vscode.FileSystemError && error.code === "NoPermissions",
  );
  await assert.rejects(
    () => game.provider.readDirectory(uri("/home/missing")),
    error => error instanceof vscode.FileSystemError && error.code === "FileNotFound",
  );

  const file = uri("/home/main.cx");
  assert.equal(Buffer.from(await game.provider.readFile(file)).toString("utf8"), "home script");
  await game.provider.writeFile(file, Buffer.from("updated"), { create: false, overwrite: true });
  assert.equal(Buffer.from(await game.provider.readFile(file)).toString("utf8"), "updated");

  const newFile = uri("/home/new.cx");
  await game.provider.writeFile(newFile, Buffer.from("created"), { create: true, overwrite: false });
  await assert.rejects(
    () => game.provider.writeFile(newFile, Buffer.from("duplicate"), { create: true, overwrite: false }),
    error => error instanceof vscode.FileSystemError && error.code === "FileExists",
  );
  await assert.rejects(
    () => game.provider.writeFile(uri("/home/absent.cx"), Buffer.from("missing"), { create: false, overwrite: true }),
    error => error instanceof vscode.FileSystemError && error.code === "FileNotFound",
  );

  await game.provider.createDirectory(uri("/home/projects"));
  await assert.rejects(
    () => game.provider.createDirectory(uri("/home/projects")),
    error => error instanceof vscode.FileSystemError && error.code === "FileExists",
  );
  const homeEntries = await game.provider.readDirectory(uri("/home"));
  assert.ok(homeEntries.some(([name, type]) => name === "projects" && type === vscode.FileType.Directory));

  await game.provider.createDirectory(uri("/home/projects/nested"));
  await game.provider.writeFile(uri("/home/projects/nested/file.cx"), Buffer.from("nested"), { create: true, overwrite: false });
  await assert.rejects(
    () => game.provider.delete(uri("/home/projects"), { recursive: false }),
    error => error instanceof vscode.FileSystemError && error.code === "NoPermissions",
  );
  await game.provider.rename(uri("/home/projects"), uri("/home/renamed"), { overwrite: false });
  assert.equal(Buffer.from(await game.provider.readFile(uri("/home/renamed/nested/file.cx"))).toString("utf8"), "nested");
  await assert.rejects(
    () => game.provider.rename(uri("/home/renamed/nested/file.cx"), uri("/ironworks/test.cx"), { overwrite: true }),
    error => error instanceof vscode.FileSystemError && error.code === "FileExists",
  );
  assert.equal(Buffer.from(await game.provider.readFile(uri("/home/renamed/nested/file.cx"))).toString("utf8"), "nested");

  await assert.rejects(
    () => game.provider.rename(uri("/home/renamed/nested/file.cx"), uri("/ironworks/cross-server.cx"), { overwrite: false }),
    error => error instanceof vscode.FileSystemError && error.code === "Unavailable",
  );

  const events = [];
  const subscription = game.provider.onDidChangeFile(changes => events.push(...changes));
  game.provider.handleNotification("files.changed", {
    serverId: "home-id", path: "main.cx", kind: "changed", isDirectory: false,
  });
  subscription.dispose();
  assert.ok(events.some(event => event.uri.toString() === file.toString()));
  assert.ok(events.some(event => event.uri.toString() === uri("/home").toString()));

  // A notification must invalidate cached metadata so stat/read observes external edits.
  const beforeExternalChange = await game.provider.stat(file);
  const externalFile = game.file("changed outside VS Code");
  game.files.get("home-id").set("main.cx", externalFile);
  game.provider.handleNotification("files.changed", {
    serverId: "home-id", path: "main.cx", kind: "changed", isDirectory: false,
  });
  const afterExternalChange = await game.provider.stat(file);
  assert.notEqual(afterExternalChange.size, beforeExternalChange.size);
  assert.equal(Buffer.from(await game.provider.readFile(file)).toString("utf8"), "changed outside VS Code");

  // A stale editor write is rejected rather than silently replacing the external edit.
  await assert.rejects(
    () => game.provider.writeFile(file, Buffer.from("stale editor buffer"), { create: false, overwrite: true }),
    error => error instanceof vscode.FileSystemError && error.code === "Unavailable",
  );
  game.provider.handleNotification("files.changed", {
    serverId: "home-id", path: "main.cx", kind: "changed", isDirectory: false,
  });
  await game.provider.readFile(file);
  await game.provider.writeFile(file, Buffer.from("reloaded and saved"), { create: false, overwrite: true });
  assert.equal(Buffer.from(await game.provider.readFile(file)).toString("utf8"), "reloaded and saved");

  await game.provider.delete(uri("/home/renamed"), { recursive: true });
  await assert.rejects(
    () => game.provider.readDirectory(uri("/home/renamed")),
    error => error instanceof vscode.FileSystemError,
  );

  console.log("VS Code filesystem Extension Host tests passed.");
};
