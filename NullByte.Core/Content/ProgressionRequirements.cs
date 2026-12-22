using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record ProgressionRequirements(
    ImmutableDictionary<string, int> Skills,
    decimal Money = 0m,
    int InstalledAugmentations = 0,
    string CompanyId = "",
    double CompanyReputation = 0d);
