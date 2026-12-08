namespace NullByte.Domain.Files;

/// <summary>Resolves player-entered paths relative to an existing working directory.</summary>
public static class PathResolver
{
    public static bool TryResolve(string currentDirectory, string typed, out string resolved, out string error)
    {
        ArgumentNullException.ThrowIfNull(currentDirectory);
        ArgumentNullException.ThrowIfNull(typed);
        var absolute = typed.StartsWith('/');
        var rest = absolute ? typed[1..] : typed;
        if (rest.EndsWith('/')) rest = rest[..^1];
        var segments = new List<string>();
        if (!absolute && currentDirectory.Length > 0) segments.AddRange(currentDirectory.Split('/'));
        if (rest.Length > 0)
        {
            foreach (var segment in rest.Split('/'))
            {
                if (segment == ".") continue;
                if (segment == "..")
                {
                    if (segments.Count > 0) segments.RemoveAt(segments.Count - 1);
                    continue;
                }
                segments.Add(segment);
            }
        }
        return VirtualPath.TryNormalizeDirectory(string.Join('/', segments), out resolved, out error);
    }

    public static bool TryResolveFile(string currentDirectory, string typed, out string resolved, out string error)
    {
        if (!TryResolve(currentDirectory, typed, out resolved, out error)) return false;
        if (resolved.Length != 0) return true;
        error = "A file path cannot be empty.";
        return false;
    }
}
