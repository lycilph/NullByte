using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Hardware;

public sealed record HardwareDefinition(
    string Id,
    string Name,
    string Description,
    decimal Price,
    HardwareOwnershipScope OwnershipScope,
    ImmutableArray<string> Prerequisites,
    ImmutableArray<HardwareEffect> Effects);
