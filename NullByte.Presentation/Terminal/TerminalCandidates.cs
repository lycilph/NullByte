namespace NullByte.Presentation.Terminal;

public static class TerminalCandidates
{
    public static IReadOnlyList<string> Normalize(IEnumerable<string> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        return candidates
            .Where(candidate => !string.IsNullOrEmpty(candidate))
            .OrderBy(candidate => candidate, StringComparer.OrdinalIgnoreCase)
            .ThenBy(candidate => candidate, StringComparer.Ordinal)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
