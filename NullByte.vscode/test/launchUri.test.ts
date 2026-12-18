import assert from "node:assert/strict";
import test from "node:test";
import { isLaunchUri, LAUNCH_URI_AUTHORITY, LAUNCH_URI_PATH } from "../src/launchUri";

test("isLaunchUri_GameLaunchUri_ReturnsTrue", () => {
  assert.equal(isLaunchUri({
    scheme: "vscode",
    authority: LAUNCH_URI_AUTHORITY,
    path: LAUNCH_URI_PATH,
  }), true);
});

test("isLaunchUri_WrongAuthority_ReturnsFalse", () => {
  assert.equal(isLaunchUri({
    scheme: "vscode",
    authority: "other.extension",
    path: LAUNCH_URI_PATH,
  }), false);
});

test("isLaunchUri_WrongPath_ReturnsFalse", () => {
  assert.equal(isLaunchUri({
    scheme: "vscode",
    authority: LAUNCH_URI_AUTHORITY,
    path: "/connect",
  }), false);
});

test("isLaunchUri_WrongScheme_ReturnsFalse", () => {
  assert.equal(isLaunchUri({
    scheme: "nullbyte",
    authority: LAUNCH_URI_AUTHORITY,
    path: LAUNCH_URI_PATH,
  }), false);
});
