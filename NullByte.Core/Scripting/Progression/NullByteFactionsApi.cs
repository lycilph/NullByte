using NullByte.Core.Domain;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Scripting.Progression;
using NullByte.Core.Services;

namespace NullByte.Core.Scripting;

/// <summary>
/// Provides the factions sub-API for scripts. It only reads, through <see cref="FactionService"/>.
/// </summary>
public sealed class NullByteFactionsApi : INullByteFactionsApi
{
    private readonly FactionService factions;
    private readonly NarrativeState? narrative;

    public NullByteFactionsApi(FactionService factions, NarrativeState? narrative = null)
    {
        this.factions = factions ?? throw new ArgumentNullException(nameof(factions));
        this.narrative = narrative;
    }

    public IReadOnlyList<string> GetFactions()
    {
        Require();
        return factions.Catalog.Factions.Select(faction => faction.Name).ToArray();
    }

    public IReadOnlyList<string> GetInvitations()
    {
        Require();
        return factions.State.Invited.Order(StringComparer.Ordinal).ToArray();
    }

    public IReadOnlyList<string> GetJoined()
    {
        Require();
        return factions.State.Joined.Order(StringComparer.Ordinal).ToArray();
    }

    public FactionInfo? GetInfo(string faction)
    {
        Require();
        ArgumentException.ThrowIfNullOrWhiteSpace(faction);

        return factions.Catalog.TryGet(faction, out var definition) ? ToInfo(definition) : null;
    }

    public double GetReputation(string faction)
    {
        Require();
        return factions.GetReputation(Find(faction).Name);
    }

    public double GetFavor(string faction)
    {
        Require();
        return factions.GetFavor(Find(faction).Name);
    }

    private FactionDefinition Find(string faction)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(faction);

        return factions.Catalog.TryGet(faction, out var definition)
            ? definition
            : throw new ArgumentException($"Unknown faction '{faction}'.", nameof(faction));
    }

    private FactionInfo ToInfo(FactionDefinition faction) => new(
        faction.Name,
        faction.Description,
        factions.State.IsJoined(faction.Name),
        factions.State.IsInvited(faction.Name),
        factions.GetReputation(faction.Name),
        factions.GetFavor(faction.Name),
        faction.WorkKinds.Select(kind => kind.ToString().ToLowerInvariant()).ToArray(),
        faction.Enemies.ToArray());

    private void Require() => narrative?.EnsureCapability("factions.inspect");
}
