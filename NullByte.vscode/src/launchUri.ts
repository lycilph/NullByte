export const LAUNCH_URI_AUTHORITY = "nullbyte.nullbyte-vscode";
export const LAUNCH_URI_PATH = "/launch";

export interface LaunchUri {
  scheme: string;
  authority: string;
  path: string;
}

export function isLaunchUri(uri: LaunchUri): boolean {
  return uri.scheme === "vscode" &&
    uri.authority === LAUNCH_URI_AUTHORITY &&
    uri.path === LAUNCH_URI_PATH;
}
