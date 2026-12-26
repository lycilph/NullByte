using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Network;

namespace NullByte.Core.Tests.Infrastructure;

internal static class TestSetup
{
    public static readonly ServerId HomeId = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    public static readonly ServerId N00dlesId = new(Guid.Parse("22222222-2222-2222-2222-222222222222"));
    public static readonly ServerId KioskId = new(Guid.Parse("33333333-3333-3333-3333-333333333333"));
    public static readonly ServerId CampusWifiId = new(Guid.Parse("44444444-4444-4444-4444-444444444444"));
    public static readonly ServerId FoodNStuffId = new(Guid.Parse("55555555-5555-5555-5555-555555555555"));
    public static readonly ServerId MissingId = new(Guid.Parse("99999999-9999-9999-9999-999999999999"));

    public static GameSetup Starter { get; } = CreateStarter();

    private static GameSetup CreateStarter()
    {
        const string readme = """
            NullByte starter node

            Type 'help' for terminal commands.
            Scan the network, connect to adjacent hosts, and run hack to earn money and experience.
            """;
        const string bootNote = """
            SYSTEM: NB-0001 initialized.
            Operator connection established.
            """;
        const string hardwareAdvert = """
            ADVERT: Kestrel-IX — premium operator cyberdeck.
            Built for long sessions and heavy network work.
            Browse the hardware catalogue from your terminal to order yours.
            """;
        const string helloScript = """
            using NullByte.ScriptApi;

            var player = await nb.GetPlayerAsync();
            nb.Print($"Hello from {player.CurrentServer}: ${player.Money:0}, hacking level {player.HackingLevel}.");

            try
            {
                var hack = await nb.HackAsync(1);
                nb.Print(hack.Succeeded
                    ? $"Hacked {hack.TargetHostname} for ${hack.MoneyStolen:0}."
                    : $"Hack failed on {hack.TargetHostname}.");
            }
            catch (ScriptApiException exception)
            {
                nb.Print($"Hack skipped: {exception.Message}");
            }
            """;

        return new GameSetup
        {
            Servers =
            [
                new ServerDefinition(HomeId, "home", 0m, 0m, 1d, 1d, 0d, 1, 0d, 8d, StartingRootAccess: true),
                new ServerDefinition(N00dlesId, "n00dles", 25_000m, 50_000m, 2d, 3d, 3d, 1, 28d, 4d, StartingRootAccess: true),
                new ServerDefinition(KioskId, "kiosk-04", 60_000m, 120_000m, 2d, 5d, 5d, 3, 25d, 4d, [ServerPort.Ssh], 1),
                new ServerDefinition(CampusWifiId, "campus-wifi", 100_000m, 200_000m, 3d, 7d, 7d, 5, 22d, 8d),
                new ServerDefinition(FoodNStuffId, "foodnstuff", 100_000m, 250_000m, 3d, 6d, 8d, 8, 25d, 8d)
            ],
            Connections =
            [
                new NetworkLink(HomeId, N00dlesId),
                new NetworkLink(HomeId, KioskId),
                new NetworkLink(HomeId, CampusWifiId),
                new NetworkLink(N00dlesId, FoodNStuffId)
            ],
            Files =
            [
                new InitialFile(HomeId, "readme.txt", readme),
                new InitialFile(HomeId, "notes/boot.txt", bootNote),
                new InitialFile(HomeId, "scripts/hello.cs", helloScript),
                new InitialFile(N00dlesId, GameContent.HardwareAdvertPath, hardwareAdvert),
                new InitialFile(N00dlesId, "hello.cs", helloScript)
            ],
            Balance = TestBalance.Default,
            Content = TestContent.Starter,
            HomeServerId = HomeId,
            RandomSeed = 0,
            Mode = ProgressionMode.Freeplay
        };
    }
}
