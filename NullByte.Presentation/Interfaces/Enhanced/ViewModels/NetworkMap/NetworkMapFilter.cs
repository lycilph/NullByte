namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;

/// <summary>
/// The Recon List's search, toggle filters and sort order as one immutable value. Pure projection of nodes;
/// the page owns the state and asks for a new result whenever any part changes.
/// </summary>
public sealed record NetworkMapFilter(
    string SearchText,
    bool ReachableOnly,
    bool RootOnly,
    bool BackdoorOnly,
    bool PortsReadyOnly,
    NetworkMapSortMode Sort)
{
    /// <summary>The trimmed search text; empty when there is no search.</summary>
    public string Query => SearchText?.Trim() ?? string.Empty;

    public bool HasSearch => Query.Length > 0;

    /// <summary>True when there is no search, or the hostname contains it (case-insensitive).</summary>
    public bool MatchesSearch(string hostname) =>
        !HasSearch || hostname.Contains(Query, StringComparison.OrdinalIgnoreCase);

    /// <summary>Filters and sorts <paramref name="nodes"/>; ties always break by hostname.</summary>
    public IReadOnlyList<NetworkMapNodeViewModel> Apply(IEnumerable<NetworkMapNodeViewModel> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        var filtered = nodes.Where(node => MatchesSearch(node.Hostname));
        if (ReachableOnly)
            filtered = filtered.Where(node => node.HopsFromCurrent is not null);
        if (RootOnly)
            filtered = filtered.Where(node => node.HasRootAccess);
        if (BackdoorOnly)
            filtered = filtered.Where(node => node.HasBackdoor);
        if (PortsReadyOnly)
            filtered = filtered.Where(node => node.IsPortsReady);

        IOrderedEnumerable<NetworkMapNodeViewModel> sorted = Sort switch
        {
            NetworkMapSortMode.Name => filtered.OrderBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
            NetworkMapSortMode.RootFirst => filtered
                .OrderBy(node => node.HasRootAccess ? 0 : 1)
                .ThenBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
            NetworkMapSortMode.BackdoorFirst => filtered
                .OrderBy(node => node.HasBackdoor ? 0 : 1)
                .ThenBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
            NetworkMapSortMode.PortsReadyFirst => filtered
                .OrderBy(node => node.IsPortsReady ? 0 : 1)
                .ThenBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
            NetworkMapSortMode.MostNeighbours => filtered
                .OrderByDescending(node => node.Neighbours.Count)
                .ThenBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
            _ => filtered
                .OrderBy(node => node.HopsFromCurrent ?? int.MaxValue)
                .ThenBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
        };

        return sorted.ToList();
    }
}
