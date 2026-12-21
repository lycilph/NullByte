using NullByte.Core.Content;
using NullByte.Core.Persistence;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Factions;

internal sealed class FactionState
{
    private readonly HashSet<string> invited = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> joined = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> reputation = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> favor = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> Invited => invited.ToArray();

    public IReadOnlyCollection<string> Joined => joined.ToArray();

    public bool IsInvited(string factionId) => invited.Contains(factionId);

    public bool IsJoined(string factionId) => joined.Contains(factionId);

    public double GetReputation(string factionId) => reputation.GetValueOrDefault(factionId);

    public double GetFavor(string factionId) => favor.GetValueOrDefault(factionId);

    public bool Invite(string factionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionId);
        return !joined.Contains(factionId) && invited.Add(factionId);
    }

    public bool Join(string factionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionId);
        if (!invited.Remove(factionId))
            return false;
        return joined.Add(factionId);
    }

    public void AddReputation(string factionId, double amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionId);
        if (!double.IsFinite(amount) || amount < 0d)
            throw new ArgumentOutOfRangeException(nameof(amount), "Faction reputation must be finite and non-negative.");
        reputation[factionId] = GetReputation(factionId) + amount;
    }

    public void AddFavor(string factionId, double amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionId);
        if (!double.IsFinite(amount) || amount < 0d)
            throw new ArgumentOutOfRangeException(nameof(amount), "Faction favor must be finite and non-negative.");
        favor[factionId] = GetFavor(factionId) + amount;
    }

    public ImmutableDictionary<string, double> FavorSnapshot =>
        favor.ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);

    public ImmutableDictionary<string, double> ReputationSnapshot =>
        reputation.ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);

    public SnapshotFactions Capture(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var entries = content.Factions
            .OrderBy(faction => faction.Id, StringComparer.OrdinalIgnoreCase)
            .Select(faction => new SnapshotFaction(
                faction.Id,
                IsInvited(faction.Id),
                IsJoined(faction.Id),
                GetReputation(faction.Id),
                GetFavor(faction.Id)))
            .ToImmutableArray();
        return new SnapshotFactions(entries);
    }

    public void Restore(SnapshotFactions snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        invited.Clear();
        joined.Clear();
        reputation.Clear();
        favor.Clear();
        foreach (var faction in snapshot.Factions)
        {
            if (faction.IsInvited)
                invited.Add(faction.Id);
            if (faction.IsJoined)
                joined.Add(faction.Id);
            if (faction.Reputation > 0d)
                reputation[faction.Id] = faction.Reputation;
            if (faction.Favor > 0d)
                favor[faction.Id] = faction.Favor;
        }
    }

    public void RestoreFavor(ImmutableDictionary<string, double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        favor.Clear();
        foreach (var pair in values)
        {
            if (pair.Value <= 0d)
                continue;
            favor[pair.Key] = pair.Value;
        }
    }
}
