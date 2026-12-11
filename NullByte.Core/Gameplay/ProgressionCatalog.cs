using NullByte.Domain.Progression;

namespace NullByte.Core.Gameplay;

/// <summary>Validated immutable progression content used by a game session.</summary>
public sealed record ProgressionCatalog(FactionCatalog Factions, AugmentationCatalog Augmentations);
