using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Player;

public sealed record SnapshotPlayer(
    decimal Money,
    ImmutableDictionary<string, double> Skills,
    string HomeServer,
    string CurrentServer,
    string CurrentDirectory,
    ImmutableArray<string> DiscoveredServers)
{
    public bool Equals(SnapshotPlayer? other) =>
        other is not null &&
        Money == other.Money &&
        SkillsEqual(Skills, other.Skills) &&
        HomeServer == other.HomeServer &&
        CurrentServer == other.CurrentServer &&
        CurrentDirectory == other.CurrentDirectory &&
        DiscoveredServers.SequenceEqual(other.DiscoveredServers);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Money);
        hash.Add(HomeServer);
        hash.Add(CurrentServer);
        hash.Add(CurrentDirectory);
        return hash.ToHashCode();
    }

    private static bool SkillsEqual(
        ImmutableDictionary<string, double>? left,
        ImmutableDictionary<string, double>? right)
    {
        if (ReferenceEquals(left, right))
            return true;
        if (left is null || right is null)
            return false;
        return left.Count == right.Count &&
               left.All(pair => right.TryGetValue(pair.Key, out var value) && value.Equals(pair.Value));
    }
}
