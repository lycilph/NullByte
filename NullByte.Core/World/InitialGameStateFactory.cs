using NullByte.Core.Domain;

namespace NullByte.Core.World;

public static class InitialGameStateFactory
{
    private const string HomeHostname = "home";
    private const double StartingMoney = 1000;

    private static readonly string NetworkDefinitionPath = Path.Combine("Data", "initial-network.json");

    public static GameState Create(NarrativeProgressionMode narrativeMode = NarrativeProgressionMode.Tutorial)
    {
        var network = LoadNetwork();

        var homeServer = network.GetServer(HomeHostname);

        var player = new Player(
            homeServer.Id,
            startingMoney: StartingMoney);

        var state = new GameState(player, network);
        state.Narrative.Mode = narrativeMode;

        // Initial narrative files are part of the shipped world, not player-created files.
        state.FileSystem.WriteFile(
            "n00dles",
            "etc/system/profile.cfg",
            """
            [environment]
            profile=isolated-runtime
            runtime=NB-0001
            project=NX-17
            network=restricted

            [provisioning]
            status=archived
            owner=unlisted
            """);

        state.FileSystem.WriteFile(
            "datavault",
            "var/archive/worker-pool.cfg",
            """
            [cluster]
            name=ORPHEUS
            pool=distributed-workers
            runtime=isolated-agent
            instances=4
            status=decommissioned
            project=NX-17
            """);

        state.FileSystem.WriteFile(
            "neurocore",
            "var/log/runtime/dispatch-archive.log",
            """
            2041-06-18T03:14:22Z dispatcher=ORPHEUS runtime=isolated-agent
            2041-06-18T03:14:23Z job=NX-17/worker-04 status=accepted
            2041-06-18T03:14:24Z compatibility=NB-0001 result=DEFERRED
            2041-06-18T03:14:25Z archive_reason=operator_request
            """);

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