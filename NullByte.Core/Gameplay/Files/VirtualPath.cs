namespace NullByte.Core.Gameplay.Files;

/// <summary>Normalized slash-separated paths inside a server's virtual file system.</summary>
public static class VirtualPath
{
    public const int MaxDepth = 8;
    public const int MaxLength = 256;

    public static string NormalizeDirectory(string path) =>
        TryNormalizeDirectory(path, out var normalized, out var error)
            ? normalized
            : throw new ArgumentException(error, nameof(path));

    public static string NormalizeFile(string path) =>
        TryNormalizeFile(path, out var normalized, out var error)
            ? normalized
            : throw new ArgumentException(error, nameof(path));

    public static bool TryNormalizeDirectory(string path, out string normalized, out string error)
    {
        if (path is null)
        {
            normalized = string.Empty;
            error = "A path is required.";
            return false;
        }

        normalized = string.Empty;
        error = string.Empty;

        var trimmed = path.StartsWith('/') ? path[1..] : path;
        if (trimmed.EndsWith('/'))
            trimmed = trimmed[..^1];
        if (trimmed.Length == 0)
            return true;

        if (trimmed.Length > MaxLength)
        {
            error = $"Paths can be at most {MaxLength} characters long.";
            return false;
        }

        var segments = trimmed.Split('/');
        if (segments.Length > MaxDepth)
        {
            error = $"Paths can be at most {MaxDepth} levels deep.";
            return false;
        }

        if (segments.Any(segment => string.IsNullOrWhiteSpace(segment) || segment is "." or ".." ||
                segment.Contains('\\') || segment.Any(char.IsControl)))
        {
            error = "Path segments must be simple names: not empty, not '.' or '..', and without backslashes.";
            return false;
        }

        normalized = trimmed;
        return true;
    }

    public static bool TryNormalizeFile(string path, out string normalized, out string error)
    {
        if (!TryNormalizeDirectory(path, out normalized, out error))
            return false;
        if (normalized.Length != 0)
            return true;

        error = "A file path cannot be empty.";
        return false;
    }

    public static bool TryResolveDirectory(string currentDirectory, string typed, out string resolved, out string error)
    {
        if (!TryResolve(currentDirectory, typed, out var combined, out error))
        {
            resolved = string.Empty;
            return false;
        }

        return TryNormalizeDirectory(combined, out resolved, out error);
    }

    public static bool TryResolveFile(string currentDirectory, string typed, out string resolved, out string error)
    {
        if (!TryResolve(currentDirectory, typed, out var combined, out error))
        {
            resolved = string.Empty;
            return false;
        }

        return TryNormalizeFile(combined, out resolved, out error);
    }

    public static string? Parent(string path)
    {
        if (path.Length == 0)
            return null;
        var index = path.LastIndexOf('/');
        return index < 0 ? string.Empty : path[..index];
    }

    public static string Name(string path)
    {
        var index = path.LastIndexOf('/');
        return index < 0 ? path : path[(index + 1)..];
    }

    public static IEnumerable<string> Ancestors(string path)
    {
        var index = path.IndexOf('/');
        while (index >= 0)
        {
            yield return path[..index];
            index = path.IndexOf('/', index + 1);
        }
    }

    private static bool TryResolve(string currentDirectory, string typed, out string combined, out string error)
    {
        combined = string.Empty;
        if (typed is null)
        {
            error = "A path is required.";
            return false;
        }

        var segments = new List<string>();
        if (!typed.StartsWith('/') && currentDirectory.Length > 0)
            segments.AddRange(currentDirectory.Split('/'));

        foreach (var segment in typed.Split('/'))
        {
            if (segment.Length == 0 || segment == ".")
                continue;
            if (segment == "..")
            {
                if (segments.Count > 0)
                    segments.RemoveAt(segments.Count - 1);
                continue;
            }

            segments.Add(segment);
        }

        combined = string.Join('/', segments);
        error = string.Empty;
        return true;
    }
}
