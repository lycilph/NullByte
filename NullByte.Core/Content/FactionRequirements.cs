namespace NullByte.Core.Content;

public sealed record FactionRequirements(
    int HackingLevel = 0,
    decimal Money = 0m,
    int InstalledAugmentations = 0);
