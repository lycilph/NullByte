using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record Requirements(
    ImmutableDictionary<string, int> Skills,
    decimal Money = 0m,
    int InstalledAugmentations = 0,
    ImmutableArray<string> BackdooredServers = default,
    ImmutableDictionary<string, double>? CompanyReputation = null)
{
    public ImmutableDictionary<string, double> CompanyReputationRequirements =>
        CompanyReputation ?? ImmutableDictionary<string, double>.Empty;

    public ImmutableArray<string> BackdooredServerRequirements =>
        BackdooredServers.IsDefault ? [] : BackdooredServers;
}
