using NullByte.Core.Content;
using NullByte.Core.Gameplay.Files;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay;

public sealed record ServerDefinition(
    string Hostname,
    decimal StartingMoney,
    decimal MaximumMoney,
    double MinimumSecurity,
    double StartingSecurity,
    double BaseDifficulty,
    int RequiredHackingLevel,
    double GrowthParameter,
    double RamGb);

public sealed record NetworkLink(string From, string To);

public sealed record InitialFile(string Hostname, string Path, string Content);

/// <summary>Startup definition for a new run: network, seeded files, player start and random seed.</summary>
public sealed record GameSetup
{
    public ImmutableArray<ServerDefinition> Servers { get; init; } = [];

    public ImmutableArray<NetworkLink> Connections { get; init; } = [];

    public ImmutableArray<InitialFile> Files { get; init; } = [];

    public string HomeHostname { get; init; } = "home";

    public string StartingDirectory { get; init; } = string.Empty;

    public double StartingHackingExperience { get; init; }

    public ulong RandomSeed { get; init; }

    public BalanceConfig Balance { get; init; } = BalanceConfig.Default;

    public GameContent Content { get; init; } = GameContent.Starter;

    public ImmutableArray<string> InitialUnlocks { get; init; } = [];

    public static GameSetup Starter { get; } = CreateStarter();

    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(Content);
        Content.Validate();
        ValidateInitialUnlocks(InitialUnlocks);
        if (Servers.IsDefaultOrEmpty)
            throw new ArgumentException("A game setup requires at least one server.", nameof(Servers));
        if (string.IsNullOrWhiteSpace(HomeHostname))
            throw new ArgumentException("A home hostname is required.", nameof(HomeHostname));
        if (!double.IsFinite(StartingHackingExperience) || StartingHackingExperience < 0)
            throw new ArgumentOutOfRangeException(nameof(StartingHackingExperience), "Starting hacking experience must be finite and non-negative.");
        if (!VirtualPath.TryNormalizeDirectory(StartingDirectory, out _, out var directoryError))
            throw new ArgumentException(directoryError, nameof(StartingDirectory));

        var hostnames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var server in Servers)
        {
            ValidateServer(server);
            if (!hostnames.Add(server.Hostname))
                throw new ArgumentException($"Duplicate server hostname '{server.Hostname}'.", nameof(Servers));
        }

        if (!hostnames.Contains(HomeHostname))
            throw new ArgumentException($"Home hostname '{HomeHostname}' is not defined in the server list.", nameof(HomeHostname));

        var links = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var link in Connections)
        {
            if (!hostnames.Contains(link.From) || !hostnames.Contains(link.To))
                throw new ArgumentException($"Connection '{link.From}' - '{link.To}' references an unknown server.", nameof(Connections));
            if (string.Equals(link.From, link.To, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"Server '{link.From}' cannot connect to itself.", nameof(Connections));
            var key = string.Compare(link.From, link.To, StringComparison.OrdinalIgnoreCase) <= 0
                ? $"{link.From}|{link.To}"
                : $"{link.To}|{link.From}";
            if (!links.Add(key))
                throw new ArgumentException($"Duplicate connection '{link.From}' - '{link.To}'.", nameof(Connections));
        }

        foreach (var file in Files)
        {
            if (!hostnames.Contains(file.Hostname))
                throw new ArgumentException($"Initial file '{file.Path}' references unknown server '{file.Hostname}'.", nameof(Files));
            if (!VirtualPath.TryNormalizeFile(file.Path, out _, out var error))
                throw new ArgumentException($"Initial file '{file.Path}' is invalid: {error}", nameof(Files));
            ArgumentNullException.ThrowIfNull(file.Content);
        }
    }

    private static void ValidateInitialUnlocks(ImmutableArray<string> unlocks)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unlockId in unlocks)
        {
            if (string.IsNullOrWhiteSpace(unlockId))
                throw new ArgumentException("Initial unlock IDs must be non-empty.", nameof(InitialUnlocks));
            if (!seen.Add(unlockId))
                throw new ArgumentException($"Duplicate initial unlock ID '{unlockId}'.", nameof(InitialUnlocks));
        }
    }

    private static void ValidateServer(ServerDefinition server)
    {
        ArgumentNullException.ThrowIfNull(server);
        if (string.IsNullOrWhiteSpace(server.Hostname) || server.Hostname != server.Hostname.Trim())
            throw new ArgumentException("Server hostnames must be non-empty and trimmed.", nameof(server));
        if (server.StartingMoney < 0 || server.MaximumMoney < 0 || server.StartingMoney > server.MaximumMoney)
            throw new ArgumentOutOfRangeException(nameof(server), "Server money must be non-negative and no greater than its maximum.");
        if (!double.IsFinite(server.MinimumSecurity) || server.MinimumSecurity < 0 ||
            !double.IsFinite(server.StartingSecurity) || server.StartingSecurity < server.MinimumSecurity)
            throw new ArgumentOutOfRangeException(nameof(server), "Server security must be finite and at least the minimum security.");
        if (!double.IsFinite(server.BaseDifficulty) || server.BaseDifficulty < 0)
            throw new ArgumentOutOfRangeException(nameof(server), "Server base difficulty must be finite and non-negative.");
        if (server.RequiredHackingLevel < 1)
            throw new ArgumentOutOfRangeException(nameof(server), "Required hacking level must be at least 1.");
        if (!double.IsFinite(server.GrowthParameter) || server.GrowthParameter < 0)
            throw new ArgumentOutOfRangeException(nameof(server), "Growth parameter must be finite and non-negative.");
        if (!double.IsFinite(server.RamGb) || server.RamGb <= 0)
            throw new ArgumentOutOfRangeException(nameof(server), "Server RAM must be finite and positive.");
    }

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
                new ServerDefinition("home", 0m, 0m, 1d, 1d, 0d, 1, 0d, 8d),
                new ServerDefinition("n00dles", 25_000m, 50_000m, 2d, 3d, 3d, 1, 28d, 4d),
                new ServerDefinition("kiosk-04", 60_000m, 120_000m, 2d, 5d, 5d, 3, 25d, 4d),
                new ServerDefinition("campus-wifi", 100_000m, 200_000m, 3d, 7d, 7d, 5, 22d, 8d),
                new ServerDefinition("foodnstuff", 100_000m, 250_000m, 3d, 6d, 8d, 8, 25d, 8d)
            ],
            Connections =
            [
                new NetworkLink("home", "n00dles"),
                new NetworkLink("home", "kiosk-04"),
                new NetworkLink("home", "campus-wifi"),
                new NetworkLink("n00dles", "foodnstuff")
            ],
            Files =
            [
                new InitialFile("home", "readme.txt", readme),
                new InitialFile("home", "notes/boot.txt", bootNote),
                new InitialFile("home", "scripts/hello.cs", helloScript),
                new InitialFile(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath, hardwareAdvert),
                new InitialFile("n00dles", "hello.cs", helloScript)
            ],
            RandomSeed = 0
        };
    }
}
