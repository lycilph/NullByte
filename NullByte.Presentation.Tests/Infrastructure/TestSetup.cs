using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Views;
using NullByte.Presentation.Content;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Infrastructure;

internal static class TestSetup
{
    private static readonly Lazy<GameSetup> StarterSetup = new(() =>
    {
        var setup = new ContentLoader().LoadDefault();
        return setup with
        {
            Balance = setup.Balance with { StartingMoney = 0m },
            Servers = setup.Servers
                .Select(server =>
                {
                    if (string.Equals(server.Hostname, "n00dles", StringComparison.OrdinalIgnoreCase))
                        return server with { StartingRootAccess = true };
                    if (string.Equals(server.Hostname, "kiosk-04", StringComparison.OrdinalIgnoreCase))
                    {
                        return server with
                        {
                            SupportedPorts = [NullByte.Core.Gameplay.Network.ServerPort.Ssh],
                            RequiredPorts = 1
                        };
                    }
                    return server;
                })
                .ToImmutableArray()
        };
    });

    public static GameSetup Starter => StarterSetup.Value;

    public static GameSetup CheckedIn => new ContentLoader().LoadDefault();

    public static HardwareView UnlockedHardware { get; } =
        new(["kestrel-ix"], [PresentationUnlockIds.EnhancedInterface]);
}
