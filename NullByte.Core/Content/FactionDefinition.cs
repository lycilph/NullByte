using NullByte.Core.Gameplay.Factions;
using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record FactionDefinition(
    string Id,
    string Name,
    string Description,
    ProgressionRequirements Requirements,
    ImmutableArray<string> Enemies,
    ImmutableArray<FactionWorkKind> WorkKinds);
