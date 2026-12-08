namespace NullByte.Domain.Files;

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

    public static bool TryNormalizeFile(string path, out string normalized, out string error)
    {
        if (!TryNormalizeDirectory(path, out normalized, out error)) return false;
        if (normalized.Length != 0) return true;
        error = "A file path cannot be empty.";
        return false;
    }

    public static bool TryNormalizeDirectory(string path, out string normalized, out string error)
    {
        ArgumentNullException.ThrowIfNull(path);
        normalized = "";
        error = "";
        var trimmed = path.StartsWith('/') ? path[1..] : path;
        if (trimmed.EndsWith('/')) trimmed = trimmed[..^1];
        if (trimmed.Length == 0) return true;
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

    public static string? Parent(string path)
    {
        if (path.Length == 0) return null;
        var index = path.LastIndexOf('/');
        return index < 0 ? "" : path[..index];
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
}
