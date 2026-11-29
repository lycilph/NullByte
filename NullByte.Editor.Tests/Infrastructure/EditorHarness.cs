using System.Text.Json;
using System.Text.Json.Nodes;
using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Formulas;
using NullByte.Core.Services;
using NullByte.Core.Time;
using NSubstitute;
using NullByte.Scripting.Compilation;
using NullByte.Scripting.Runtime;

namespace NullByte.Editor.Tests.Infrastructure;

/// <summary>An editor service on top of a small game (home and n00dles) that a test can talk to in JSON.</summary>
internal sealed class EditorHarness
{
    private readonly EditorFileService service;

    public EditorHarness(IScriptService? scripts, bool gameRunning)
    {
        var network = new Network();
        network.AddServer(TestServers.Create("home"));
        network.AddServer(TestServers.Create("n00dles"));
        network.Connect("home", "n00dles");

        State = new GameState(new Player(network.GetServer("home").Id), network);
        NetworkService = new NetworkService(State, new GameScheduler(new FakeGameClock()), new NetworkFormulas(new BalanceConfig()));

        Backend = new EditorBackend(State, new InlineGameThread(gameRunning), scripts ?? Substitute.For<IScriptService>());
        service = new EditorFileService(() => BackendAvailable ? Backend : null, new ScriptCompiler(), EditorTestSetup.LanguageService);
    }

    public GameState State { get; }

    public NetworkService NetworkService { get; }

    public EditorBackend Backend { get; }

    public VirtualFileSystem Files => State.FileSystem;

    /// <summary>Set to false to see how the service behaves when there is no game at all.</summary>
    public bool BackendAvailable { get; set; } = true;

    /// <summary>Sends a request with id 1 and returns the response.</summary>
    public async Task<JsonObject> SendAsync(string op, string path, params (string Name, object Value)[] extra)
    {
        var request = new JsonObject
        {
            ["id"] = 1,
            ["op"] = op,
            ["path"] = path
        };

        foreach (var (name, value) in extra)
            request[name] = JsonSerializer.SerializeToNode(value);

        return await SendRawAsync(request.ToJsonString());
    }

    /// <summary>Sends exactly this text, for requests that are not well formed.</summary>
    public async Task<JsonObject> SendRawAsync(string message)
    {
        var response = await service.HandleAsync(message);

        return JsonNode.Parse(response)!.AsObject();
    }
}
