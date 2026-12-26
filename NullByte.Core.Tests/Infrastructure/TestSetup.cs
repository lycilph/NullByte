using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Network;

namespace NullByte.Core.Tests.Infrastructure;

internal static class TestSetup
{
    public static GameSetup Starter { get; } = CreateStarter();

    private static ServerId Id(string value) => new(value);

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
                new ServerDefinition(Id("home"), "home", 0m, 0m, 1d, 1d, 0d, 1, 0d, 8d, StartingRootAccess: true),
                new ServerDefinition(Id("n00dles"), "n00dles", 25_000m, 50_000m, 2d, 3d, 3d, 1, 28d, 4d, StartingRootAccess: true),
                new ServerDefinition(Id("kiosk-04"), "kiosk-04", 60_000m, 120_000m, 2d, 5d, 5d, 3, 25d, 4d, [ServerPort.Ssh], 1),
                new ServerDefinition(Id("campus-wifi"), "campus-wifi", 100_000m, 200_000m, 3d, 7d, 7d, 5, 22d, 8d),
                new ServerDefinition(Id("foodnstuff"), "foodnstuff", 100_000m, 250_000m, 3d, 6d, 8d, 8, 25d, 8d)
            ],
            Connections =
            [
                new NetworkLink(Id("home"), Id("n00dles")),
                new NetworkLink(Id("home"), Id("kiosk-04")),
                new NetworkLink(Id("home"), Id("campus-wifi")),
                new NetworkLink(Id("n00dles"), Id("foodnstuff"))
            ],
            Files =
            [
                new InitialFile(Id("home"), "readme.txt", readme),
                new InitialFile(Id("home"), "notes/boot.txt", bootNote),
                new InitialFile(Id("home"), "scripts/hello.cs", helloScript),
                new InitialFile(Id(GameContent.HardwareAdvertHostname), GameContent.HardwareAdvertPath, hardwareAdvert),
                new InitialFile(Id("n00dles"), "hello.cs", helloScript)
            ],
            Balance = TestBalance.Default,
            Content = TestContent.Starter,
            HomeServerId = Id("home"),
            RandomSeed = 0
        };
    }
}
