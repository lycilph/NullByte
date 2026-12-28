namespace NullByte.ScriptApi;

/// <summary>
/// Virtual file system access through <c>nb.Files</c>. Paths are
/// root-relative virtual paths on the target server (default: the server
/// running the current script). Unknown/undiscovered servers throw
/// <see cref="ScriptApiException"/>; missing files make reads return null
/// and deletes/moves return false.
/// </summary>
public interface IScriptFilesApi
{
    /// <summary>Lists every file on the target server, including in subdirectories, as paths such as <c>tools/a.cx</c>.</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> ListAsync(string hostname = "");

    /// <summary>Reads a file's content, or null if it does not exist or is a directory.</summary>
    [RamCost(0.2)]
    Task<string?> ReadAsync(string filename, string hostname = "");

    /// <summary>Writes a file (creating it and any missing directories). Returns false if the path is invalid or a directory.</summary>
    [RamCost(0.5)]
    Task<bool> WriteAsync(string filename, string content, string hostname = "");

    /// <summary>Deletes a file from the target server.</summary>
    [RamCost(0.6)]
    Task<bool> DeleteAsync(string filename, string hostname = "");

    /// <summary>Moves or renames a file on the target server, creating missing destination directories.</summary>
    [RamCost(0.1)]
    Task<bool> MoveAsync(string sourceFilename, string destinationFilename, string hostname = "");

    /// <summary>Copies files from one server to another, preserving their paths on the destination.</summary>
    [RamCost(0.6)]
    Task<bool> CopyAsync(string sourceHostname, string destinationHostname, IReadOnlyList<string> files);
}
