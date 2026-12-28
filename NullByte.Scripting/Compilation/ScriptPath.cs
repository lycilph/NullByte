namespace NullByte.Scripting.Compilation;

/// <summary>
/// Mirror of the Domain virtual-path normalization rules (256 chars, eight
/// levels, simple segments), kept local so the scripting host never needs a
/// Domain reference. Paths are case-sensitive.
/// </summary>
internal static class ScriptPath
{
    public const int MaxDepth = 8;
    public const int MaxLength = 256;

    public static bool TryNormalizeFile(string path, out string normalized, out string error)
    {
        ArgumentNullException.ThrowIfNull(path);
        normalized = string.Empty;
        error = string.Empty;

        var trimmed = path.StartsWith('/') ? path[1..] : path;
        if (trimmed.EndsWith('/'))
            trimmed = trimmed[..^1];
        if (trimmed.Length == 0)
        {
            error = "A file path cannot be empty.";
            return false;
        }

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
}
