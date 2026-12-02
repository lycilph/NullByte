namespace NullByte.Core.Scripting.Progression;

/// <summary>
/// An augmentation, as seen by a script.
/// </summary>
/// <param name="Name">The name the console uses, e.g. <c>synaptic-bridge</c>.</param>
/// <param name="Description">What it is, in a sentence.</param>
/// <param name="Factions">The factions that sell it. Empty if every faction does (a repeatable augmentation).</param>
/// <param name="Price">What it costs now. Every augmentation bought in this run raises it.</param>
/// <param name="Reputation">The reputation with the selling faction it asks for now.</param>
/// <param name="Prerequisites">Augmentations that must be installed, or bought in this run, first.</param>
/// <param name="Effects">What it does, as a multiplier per lowercase-first modifier name, e.g. <c>hackingSkill</c> = 1.08.</param>
/// <param name="InstalledLevel">0 if it is not installed; otherwise its level (1 unless it is repeatable).</param>
/// <param name="QueuedCount">How many times it was bought in this run and waits to be installed.</param>
/// <param name="Repeatable">Whether it can be bought again and again.</param>
public sealed record AugmentationInfo(
    string Name,
    string Description,
    IReadOnlyList<string> Factions,
    double Price,
    double Reputation,
    IReadOnlyList<string> Prerequisites,
    IReadOnlyDictionary<string, double> Effects,
    int InstalledLevel,
    int QueuedCount,
    bool Repeatable);
