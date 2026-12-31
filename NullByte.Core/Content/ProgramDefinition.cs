using NullByte.Core.Gameplay.Programs;
using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record ProgramDefinition(
    string Id,
    string Name,
    string Description,
    string Tagline,
    ProgramCategory Category,
    decimal Price,
    ImmutableArray<ProgramEffect> Effects);
