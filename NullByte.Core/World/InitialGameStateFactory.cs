using NullByte.Core.Domain;
using NullByte.Core.Narrative;

namespace NullByte.Core.World;

public static class InitialGameStateFactory
{
    private const string HomeHostname = "home";
    private const double StartingMoney = 1000;

    public static GameState Create(NarrativeProgressionMode narrativeMode = NarrativeProgressionMode.Tutorial)
    {
        var network = new NetworkLoader().Load(NetworkContentFactory.LoadDefaultDefinition());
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
}
