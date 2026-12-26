using NullByte.Core.Content;
using NullByte.Core.Gameplay.Requirements;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Factions;

internal sealed class FactionState : IFactionStateView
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

    public bool IsBlockedByEnemy(FactionDefinition faction)
    {
        ArgumentNullException.ThrowIfNull(faction);
        if (faction.Enemies.IsDefaultOrEmpty)
            return false;

        return faction.Enemies.Any(IsJoined);
    }

    public ImmutableArray<string> GetEligibleInvitations(RequirementState state)
    {
        var builder = ImmutableArray.CreateBuilder<string>();
        foreach (var faction in state.Content.Factions.OrderBy(faction => faction.Id, StringComparer.OrdinalIgnoreCase))
        {
            if (IsInvited(faction.Id) || IsJoined(faction.Id))
                continue;
            if (IsBlockedByEnemy(faction))
                continue;
            if (!RequirementRules.Meets(state, faction.Requirements))
                continue;
            builder.Add(faction.Id);
        }

        return builder.ToImmutable();
    }

    public bool IsEnemyOfJoined(FactionDefinition faction) => IsBlockedByEnemy(faction);

    public ImmutableArray<string> InviteEligible(RequirementState state)
    {
        var eligible = GetEligibleInvitations(state);
        foreach (var factionId in eligible)
            Invite(factionId);
        return eligible;
    }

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

    internal static void ValidateSnapshot(SnapshotFactions? factions, SnapshotValidationContext context)
    {
        if (factions is null)
            throw new ArgumentException("Save snapshot is missing faction state.");
        if (factions.Factions.IsDefault)
            throw new ArgumentException("Save snapshot is missing faction state.");

        var content = context.Content;
        var definitions = content.Factions.ToDictionary(
            faction => faction.Id,
            StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var faction in factions.Factions)
        {
            if (faction is null)
                throw new ArgumentException("Save snapshot contains a null faction entry.");
            if (string.IsNullOrWhiteSpace(faction.Id))
                throw new ArgumentException("Save snapshot faction entries require an ID.");
            if (!definitions.TryGetValue(faction.Id, out var definition))
                throw new ArgumentException($"Save snapshot references unknown faction '{faction.Id}'.");
            if (!seen.Add(faction.Id))
                throw new ArgumentException($"Save snapshot contains duplicate faction '{faction.Id}'.");
            if (faction.IsInvited && faction.IsJoined)
                throw new ArgumentException($"Save snapshot faction '{faction.Id}' cannot be both invited and joined.");
            if (!double.IsFinite(faction.Reputation) || faction.Reputation < 0d)
                throw new ArgumentException($"Saved reputation for faction '{definition.Id}' must be finite and non-negative.");
            if (!double.IsFinite(faction.Favor) || faction.Favor < 0d)
                throw new ArgumentException($"Saved favor for faction '{definition.Id}' must be finite and non-negative.");
        }

        if (seen.Count != definitions.Count)
            throw new ArgumentException("Save snapshot is missing state for one or more factions.");
    }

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

    public void ReplaceFavor(ImmutableDictionary<string, double> values)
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
