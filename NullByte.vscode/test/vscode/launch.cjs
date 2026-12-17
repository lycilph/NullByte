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
  await runTests({
    extensionDevelopmentPath: path.resolve(__dirname, "../.."),
    extensionTestsPath: path.join(__dirname, "runTest.cjs"),
    launchArgs: ["--disable-workspace-trust", "--disable-gpu"],
  });
}
main().catch(error => { console.error("VS Code Extension Host tests failed:", error); process.exitCode = 1; });
