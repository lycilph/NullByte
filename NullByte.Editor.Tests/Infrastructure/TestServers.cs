using NullByte.Core.Domain;

namespace NullByte.Editor.Tests.Infrastructure;

internal static class TestServers
{
    public static Server Create(string hostname) => new(
        hostname,
        maximumMoney: 0,
        startingMoney: 0,
        baseDifficulty: 1,
        minimumSecurity: 1,
        startingSecurity: 1,
        requiredHackingLevel: 1,
        growthParameter: 0,
        maximumRam: 8);
}
