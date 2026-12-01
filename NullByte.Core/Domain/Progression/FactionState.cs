using System.Diagnostics;

namespace NullByte.Core.Domain.Progression;

/// <summary>
/// The player's standing with the factions: who has invited them, which ones they have joined,
/// the reputation earned in this run and the favor kept from earlier runs.
/// </summary>
/// <remarks>
/// Reputation is lost when augmentations are installed, but turns into favor, which stays.
/// Only <c>FactionService</c>, <c>ActivitySystem</c> and the prestige code change it.
/// Faction names are matched ignoring case.
/// </remarks>
[DebuggerDisplay("Invited: {invited.Count}, Joined: {joined.Count}")]
public sealed class FactionState
{
    private readonly HashSet<string> invited = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> joined = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> reputation = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> favor = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Factions that have invited the player, and that the player has not joined.</summary>
    public IReadOnlyCollection<string> Invited => invited;

    public IReadOnlyCollection<string> Joined => joined;

    /// <summary>Reputation earned in this run, by faction. Factions with none are missing.</summary>
    public IReadOnlyDictionary<string, double> Reputation => reputation;

    /// <summary>Favor kept from earlier runs, by faction. Factions with none are missing.</summary>
    public IReadOnlyDictionary<string, double> Favor => favor;

    public bool IsInvited(string faction) => invited.Contains(faction);

    public bool IsJoined(string faction) => joined.Contains(faction);

    public double GetReputation(string faction) => reputation.GetValueOrDefault(faction);

    public double GetFavor(string faction) => favor.GetValueOrDefault(faction);

    internal bool Invite(string faction) => !joined.Contains(faction) && invited.Add(faction);

    internal void Uninvite(string faction) => invited.Remove(faction);

    internal void Join(string faction)
    {
        invited.Remove(faction);
        joined.Add(faction);
    }

    internal void AddReputation(string faction, double amount)
    {
        if (!double.IsFinite(amount) || amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Reputation must be a finite, non-negative value.");

        reputation[faction] = GetReputation(faction) + amount;
    }

    internal void SetFavor(string faction, double amount)
    {
        if (!double.IsFinite(amount) || amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Favor must be a finite, non-negative value.");

        favor[faction] = amount;
    }
}
