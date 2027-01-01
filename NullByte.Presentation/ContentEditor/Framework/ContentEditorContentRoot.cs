using NullByte.Presentation.Content;
using System.IO;

namespace NullByte.Presentation.ContentEditor.Framework;

/// <summary>
/// Resolves the writable content root used by the development content editor.
/// Prefers an explicit environment override and then a repository authoring root,
/// falling back to the build-output content directory for packaged runs.
/// </summary>
public static class ContentEditorContentRoot
{
    public const string EnvironmentVariable = "NULLBYTE_CONTENT_ROOT";

    public static string ResolveDefault(
        string? workingDirectory = null,
        string? applicationDirectory = null,
        string? fallbackDirectory = null)
    {
        var configured = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(configured))
            return Path.GetFullPath(configured);

        var working = Path.GetFullPath(workingDirectory ?? Directory.GetCurrentDirectory());
        var workingCandidate = Path.Combine(working, "Content");
        if (IsAuthoringRoot(working, workingCandidate))
            return workingCandidate;

        var start = new DirectoryInfo(Path.GetFullPath(applicationDirectory ?? AppContext.BaseDirectory));
        for (var directory = start; directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "Content");
            if (IsAuthoringRoot(directory.FullName, candidate))
                return candidate;
        }

        return Path.GetFullPath(fallbackDirectory ?? ContentLoader.DefaultDirectory);
    }

    private static bool IsAuthoringRoot(string root, string contentDirectory) =>
        File.Exists(Path.Combine(contentDirectory, "manifest.json")) &&
        (File.Exists(Path.Combine(root, "NullByte.slnx")) ||
         Directory.Exists(Path.Combine(root, ".git")));
}
