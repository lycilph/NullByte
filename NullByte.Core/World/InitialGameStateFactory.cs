using NullByte.Core.Domain;
using NullByte.Core.Narrative;

namespace NullByte.Core.World;

public static class InitialGameStateFactory
{
    private const string HomeHostname = "home";
    private const double StartingMoney = 1000;

    private static readonly string NetworkDefinitionPath = Path.Combine("Data", "initial-network.json");

    public static GameState Create(NarrativeProgressionMode narrativeMode = NarrativeProgressionMode.Tutorial)
    {
        var network = LoadNetwork();
        var narrativeContent = NarrativeContentFactory.CreateDefault();

        var homeServer = network.GetServer(HomeHostname);

        var player = new Player(
            homeServer.Id,
            startingMoney: StartingMoney);

        var state = new GameState(player, network);
        state.Narrative.Mode = narrativeMode;

        // Seed authored narrative discovery files through the normal virtual filesystem.
        foreach (var discovery in narrativeContent.Discoveries)
            state.FileSystem.WriteFile(discovery.Hostname, discovery.Path, discovery.FileContent);

        return state;
    }

    private static Network LoadNetwork()
    {
        var path = Path.Combine(AppContext.BaseDirectory, NetworkDefinitionPath);
        if (!File.Exists(path))
            throw new FileNotFoundException("The initial network definition could not be found.", path);

        var json = File.ReadAllText(path);
        var loader = new NetworkLoader();
        return loader.Load(json);
    }
}
