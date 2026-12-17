const fs = require("node:fs");
const os = require("node:os");
const path = require("node:path");
const { Module } = require("node:module");

const binDirectory = process.env.PATH.split(path.delimiter).find(entry =>
  entry.includes("_npx") && entry.split(path.sep).includes(".bin") &&
  entry.split(path.sep).includes("node_modules"));
if (!binDirectory) throw new Error("Could not locate npm-exec package directory.");
const nodeModulesDirectory = path.resolve(binDirectory, "..");
process.env.NODE_PATH = [nodeModulesDirectory, process.env.NODE_PATH].filter(Boolean).join(path.delimiter);
Module._initPaths();
const { runTests } = require("@vscode/test-electron");

async function main() {
  const workspaceRoot = fs.mkdtempSync(path.join(os.tmpdir(), "nullbyte-vscode-host-"));
  const workspaceA = path.join(workspaceRoot, "existing-project");
  const workspaceB = path.join(workspaceRoot, "another-project");
  fs.mkdirSync(workspaceA);
  fs.mkdirSync(workspaceB);
  const workspaceFile = path.join(workspaceRoot, "existing-projects.code-workspace");
  fs.writeFileSync(workspaceFile, JSON.stringify({
    folders: [
      { path: workspaceA, name: "Existing Project" },
      { path: workspaceB, name: "Another Project" },
    ],
  }, null, 2));

  try {
    await runTests({
      extensionDevelopmentPath: path.resolve(__dirname, "../.."),
      extensionTestsPath: path.join(__dirname, "runTest.cjs"),
      launchArgs: [workspaceFile, "--disable-workspace-trust", "--disable-gpu"],
    });
  } finally {
    fs.rmSync(workspaceRoot, { recursive: true, force: true });
  }
}
main().catch(error => { console.error("VS Code Extension Host tests failed:", error); process.exitCode = 1; });
