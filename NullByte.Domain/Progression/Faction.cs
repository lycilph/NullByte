namespace NullByte.Domain.Progression;

public sealed record Faction(
    string Id,
    string Name,
    string Description,
    FactionRequirements Requirements,
    IReadOnlyList<string> Enemies,
    IReadOnlyList<FactionWorkKind> WorkKinds);
