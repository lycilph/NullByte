namespace NullByte.Core.Scripting.Progression;

/// <summary>
/// A faction, as seen by a script.
/// </summary>
/// <param name="Name">The name the console uses, e.g. <c>ghostline</c>.</param>
/// <param name="Description">What it is, in a sentence.</param>
/// <param name="Joined">Whether the player is a member.</param>
/// <param name="Invited">Whether the faction has invited the player and the player has not joined yet.</param>
/// <param name="Reputation">The reputation earned with it in this run.</param>
/// <param name="Favor">The favor kept from earlier runs.</param>
/// <param name="Work">The kinds of work members can do for it: <c>hacking</c>, <c>field</c> or <c>security</c>.</param>
/// <param name="Enemies">Factions that cannot be joined together with it.</param>
public sealed record FactionInfo(
    string Name,
    string Description,
    bool Joined,
    bool Invited,
    double Reputation,
    double Favor,
    IReadOnlyList<string> Work,
    IReadOnlyList<string> Enemies);
