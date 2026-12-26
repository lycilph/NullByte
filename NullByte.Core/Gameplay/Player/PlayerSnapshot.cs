using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Player;

public sealed record SnapshotPlayer(
    decimal Money,
    ImmutableDictionary<string, double> Skills,
    ServerId HomeServerId,
    ServerId CurrentServerId,
    string CurrentDirectory,
    ImmutableArray<ServerId> DiscoveredServers)
{
    public bool Equals(SnapshotPlayer? other) =>
        other is not null &&
        Money == other.Money &&
        SkillsEqual(Skills, other.Skills) &&
        HomeServerId == other.HomeServerId &&
        CurrentServerId == other.CurrentServerId &&
        CurrentDirectory == other.CurrentDirectory &&
        DiscoveredServers.SequenceEqual(other.DiscoveredServers);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Money);
        hash.Add(HomeServerId);
        hash.Add(CurrentServerId);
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
