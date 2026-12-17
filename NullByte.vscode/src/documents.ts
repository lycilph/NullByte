export interface DocumentUriLike {
  scheme: string;
  path: string;
}

/** Whether a document URI belongs to a NullByte .cx game script. */
export function isGameScriptUri(uri: DocumentUriLike): boolean {
  return uri.scheme === "nullbyte" &&
    uri.path.toLocaleLowerCase("en-US").endsWith(".cx");
}
