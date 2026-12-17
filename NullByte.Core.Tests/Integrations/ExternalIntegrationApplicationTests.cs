using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Domain.Activities;
using NullByte.Core.Integrations;
using NullByte.Core.Scripting;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.Integrations;

public sealed class ExternalIntegrationApplicationTests
{
    private static readonly Actor Integration = new(ActorKind.Integration, "vscode-session-test");

    [Fact]
    public async Task ListServersAsync_WhenMultipleServersAreDiscovered_ReturnsAllDiscoveredServers()
    {
        await using var session = CreateSession(out var home);
        var application = CreateApplication(session);

        var result = await application.ListServersAsync(
            Integration,
            TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Servers.Count);
        Assert.Contains(result.Servers, server => server.ServerId == home.Id.Value && server.IsCurrent);
        Assert.Contains(result.Servers, server => server.Hostname == "remote" && !server.IsCurrent);
    }

    [Fact]
    public async Task ListDirectoryAsync_WhenDirectoryExists_UsesIntegrationActorCommand()
    {
        await using var session = CreateSession(out var home);
        var application = CreateApplication(session);

        var result = await application.ListDirectoryAsync(
            Integration,
            home.Id.Value,
            "scripts",
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal("scripts", result.Value!.Directory);
        var entry = Assert.Single(result.Value.Entries);
        Assert.Equal("main.cs", entry.Name);
        Assert.False(entry.IsDirectory);
    }

    [Fact]
    public async Task ReadFileAsync_WhenFileExists_ReturnsEditorFileResult()
    {
        await using var session = CreateSession(out var home);
        var application = CreateApplication(session);

        var result = await application.ReadFileAsync(
            Integration,
            home.Id.Value,
            "scripts/main.cs",
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(home.Id.ToString(), result.Value!.ServerId);
        Assert.Equal("scripts/main.cs", result.Value.Path);
        Assert.Equal("initial content", result.Value.Content);
    }

    [Fact]
    public async Task WriteFileAsync_WhenExpectedTimestampMatches_UpdatesFile()
    {
        await using var session = CreateSession(out var home);
        var application = CreateApplication(session);
        var read = await application.ReadFileAsync(
            Integration,
            home.Id.Value,
            "scripts/main.cs",
            TestContext.Current.CancellationToken);
        Assert.True(read.IsSuccess, read.Message);

        var write = await application.WriteFileAsync(
            Integration,
            home.Id.Value,
            "scripts/main.cs",
            "updated content",
            read.Value!.ModifiedAt,
            mustNotExist: false,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(write.IsSuccess, write.Message);
        Assert.Equal("updated content", write.Value!.Content);
    }

    [Fact]
    public async Task ManageFileSystemAsync_WhenCreatingDirectory_CreatesItOnTargetServer()
    {
        await using var session = CreateSession(out var home, out var state);
        var application = CreateApplication(session);

        var result = await application.ManageFileSystemAsync(
            Integration,
            home.Id.Value,
            EditorFileSystemOperation.CreateDirectory,
            "created",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Message);
        Assert.True(state.FileSystem.DirectoryExists(home.Id, "created"));
    }

    [Fact]
    public async Task ManageFileSystemAsync_WhenDestinationExists_RejectsMoveWithoutReplacingIt()
    {
        await using var session = CreateSession(out var home, out var state);
        var application = CreateApplication(session);
        var destination = await application.WriteFileAsync(
            Integration,
            home.Id.Value,
            "scripts/other.cs",
            "destination",
            expectedModifiedAt: null,
            mustNotExist: true,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(destination.IsSuccess, destination.Message);

        var result = await application.ManageFileSystemAsync(
            Integration,
            home.Id.Value,
            EditorFileSystemOperation.Move,
            "scripts/main.cs",
            "scripts/other.cs",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal("destination-already-exists", result.Code);
        Assert.True(state.FileSystem.TryReadFile(home.Id, "scripts/main.cs", out _));
        Assert.True(state.FileSystem.TryReadFile(home.Id, "scripts/other.cs", out var content));
        Assert.Equal("destination", content);
    }

    [Fact]
    public async Task GetRamCostAsync_WhenCalledWithIntegrationActor_ReturnsLanguageServiceAnalysis()
    {
        await using var session = CreateSession(out var home);
        var application = CreateApplication(session);

        var result = await application.GetRamCostAsync(
            Integration,
            home.Id.Value,
            "document-ram",
            "scripts/main.cx",
            "await nb.Server.HackAsync();",
            4,
            [],
            TestContext.Current.CancellationToken);

        Assert.Equal(3.3, result.TotalGb!.Value, precision: 6);
        Assert.Contains(result.Breakdown, item => item.Label == "Server.HackAsync()");
    }

    [Fact]
    public async Task RunScriptAsync_WhenAuthorized_UsesGameLauncherForDiscoveredServer()
    {
        await using var session = CreateSession(out var home);
        var launcher = new StubScriptLauncher();
        var application = new ExternalIntegrationApplication(
            session,
            new StubLanguageService(),
            new StubSourceSnapshotProvider(),
            launcher);

        var result = await application.RunScriptAsync(
            Integration,
            home.Id.Value,
            "scripts/main.cs",
            ["hello", "world"],
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal(42, result.Pid);
        Assert.Equal("home", launcher.Hostname);
        Assert.Equal("scripts/main.cs", launcher.FileName);
        Assert.Equal(["hello", "world"], launcher.Arguments);
        Assert.Equal(1, launcher.Threads);
    }

    [Fact]
    public async Task RunScriptAsync_WhenTargetServerIsDiscoveredButNotCurrent_RejectsWithoutLaunching()
    {
        await using var session = CreateSession(out _, out var state);
        var remote = state.Network.FindByHostname("remote");
        Assert.NotNull(remote);
        state.FileSystem.WriteFile(remote.Id, "scripts/main.cs", "remote content");

        var launcher = new StubScriptLauncher();
        var application = new ExternalIntegrationApplication(
            session,
            new StubLanguageService(),
            new StubSourceSnapshotProvider(),
            launcher);

        var result = await application.RunScriptAsync(
            Integration,
            remote.Id.Value,
            "scripts/main.cs",
            [],
            TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Contains("connected", result.FailureMessage!, StringComparison.OrdinalIgnoreCase);
        Assert.Null(launcher.Hostname);
    }

    [Fact]
    public async Task SubscribeToEvents_WhenGameFileChanges_ForwardsFileChangedEvent()
    {
        await using var session = CreateSession(out var home);
        var application = CreateApplication(session);
        var changed = new TaskCompletionSource<FileChangedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = application.SubscribeToEvents(gameEvent =>
        {
            if (gameEvent is FileChangedEvent fileChanged)
                changed.TrySetResult(fileChanged);
        });

        var read = await application.ReadFileAsync(
            Integration, home.Id.Value, "scripts/main.cs", TestContext.Current.CancellationToken);
        Assert.True(read.IsSuccess, read.Message);

        var write = await application.WriteFileAsync(
            Integration, home.Id.Value, "scripts/main.cs", "changed",
            read.Value!.ModifiedAt, mustNotExist: false,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(write.IsSuccess, write.Message);

        var notification = await changed.Task.WaitAsync(
            TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
        Assert.Equal(home.Id.Value, notification.ServerId);
        Assert.Equal("scripts/main.cs", notification.Path);
        Assert.Equal("changed", notification.Kind);
        Assert.False(notification.IsDirectory);
    }

    [Fact]
    public async Task WriteFileAsync_WhenCreatingNewFile_RequiresCreateOnlyExpectation()
    {
        await using var session = CreateSession(out var home);
        var application = CreateApplication(session);

        var write = await application.WriteFileAsync(
            Integration,
            home.Id.Value,
            "scripts/new.cs",
            "new content",
            expectedModifiedAt: null,
            mustNotExist: true,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(write.IsSuccess, write.Message);
        Assert.Equal("new content", write.Value!.Content);
    }

    [Fact]
    public async Task WriteFileAsync_WhenOverwriteHasNoExpectedTimestamp_RejectsRequest()
    {
        await using var session = CreateSession(out var home);
        var application = CreateApplication(session);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            application.WriteFileAsync(
                Integration,
                home.Id.Value,
                "scripts/main.cs",
                "must not overwrite",
                expectedModifiedAt: null,
                mustNotExist: false,
                cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReadFileAsync_WhenActorIsNotAnIntegration_RejectsRequest()
    {
        await using var session = CreateSession(out var home);
        var application = CreateApplication(session);
        var uiActor = new Actor(ActorKind.Ui, string.Empty);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            application.ReadFileAsync(
                uiActor,
                home.Id.Value,
                "scripts/main.cs",
                TestContext.Current.CancellationToken));
    }

    private static IGameSession CreateSession(out Server home) =>
        CreateSession(out home, out _);

    private static IGameSession CreateSession(out Server home, out GameState state)
    {
        home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8);
        var remote = new Server(new ServerId(Guid.NewGuid()), "remote", 0, 0, 1, 1, 8);
        var network = new Network();
        network.AddServer(home);
        network.AddServer(remote);
        var player = new Player(0, home.Id);
        player.DiscoverServer(remote.Id);
        state = new GameState(player, network, DateTimeOffset.UnixEpoch);
        state.FileSystem.WriteFile(home.Id, "scripts/main.cs", "initial content");

        var commands = new CommandHandlerRegistry();
        commands.Register(new EditorFileCommandHandler());
        commands.Register(new EditorDirectoryCommandHandler());
        commands.Register(new EditorFileSystemCommandHandler());
        commands.Register(new IntegrationScriptRunCommandHandler());

        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetNetworkOverviewQueryHandler());
        var game = new Game(
            state,
            commands,
            AllowAllActorPolicy.Instance,
            queryHandlers: queries,
            activityCatalog: ActivityCatalog.Empty);
        return new GameSession(game);
    }

    private static IExternalIntegrationApplication CreateApplication(IGameSession session) =>
        new ExternalIntegrationApplication(
            session,
            new StubLanguageService(),
            new StubSourceSnapshotProvider(),
            new StubScriptLauncher());

    private sealed class StubScriptLauncher : IScriptLauncher
    {
        public string? Hostname { get; private set; }
        public string? FileName { get; private set; }
        public IReadOnlyList<string> Arguments { get; private set; } = [];
        public int Threads { get; private set; }
        public event Action<ScriptProcessInfo>? ProcessStarted { add { } remove { } }
        public event Action<ScriptProcessInfo>? ProcessCompleted { add { } remove { } }
        public event Action<ScriptProcessInfo, Exception>? ProcessFailed { add { } remove { } }
        public event Action<ScriptProcessInfo>? ProcessKilled { add { } remove { } }
        public event Action<ScriptProcessInfo>? ProcessTerminated { add { } remove { } }
        public event Action<int, string>? ProcessOutput { add { } remove { } }

        public Task<ScriptStartResult> StartAsync(string hostname, string filename, IReadOnlyList<string> args, int threads, CancellationToken cancellationToken = default)
        {
            Hostname = hostname;
            FileName = filename;
            Arguments = args.ToArray();
            Threads = threads;
            return Task.FromResult(ScriptStartResult.Success(42));
        }

        public Task<ScriptRamResult> MeasureRamAsync(string hostname, string filename, CancellationToken cancellationToken = default) =>
            Task.FromResult(ScriptRamResult.Failure("Not used."));
        public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) => [];
        public bool Kill(int pid) => false;
        public int KillAll() => 0;
        public bool ScriptRunning(string filename, string hostname) => false;
        public Task<double> GetScriptRamAsync(string filename, string hostname, CancellationToken cancellationToken = default) => Task.FromResult(0d);
        public double GetUsedRam(string hostname) => 0;
        public double GetUsedRam(Guid serverId) => 0;
    }

    private sealed class StubLanguageService : IScriptLanguageService
    {
        public Task<ScriptCompletionResult> GetCompletionsAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ScriptCompletionResult(
                request.DocumentId, request.DocumentVersion, request.CaretOffset, []));

        public Task<ScriptHoverResult?> GetHoverAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ScriptHoverResult?>(null);

        public Task<ScriptSignatureHelp?> GetSignatureHelpAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ScriptSignatureHelp?>(null);

        public Task<ScriptDefinitionResult?> GetDefinitionAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ScriptDefinitionResult?>(null);

        public Task<IReadOnlyList<ScriptDiagnosticInfo>> GetDiagnosticsAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ScriptDiagnosticInfo>>([]);

        public Task<ScriptRamCostResult> GetRamCostAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ScriptRamCostResult(
                3.3,
                [new ScriptRamCostComponent("Base script cost", 1.6),
                 new ScriptRamCostComponent("Server.HackAsync()", 1.7)],
                []));
    }

    private sealed class StubSourceSnapshotProvider : IScriptSourceSnapshotProvider
    {
        public Task<IReadOnlyList<ScriptSourceFile>> GetIncludedSourcesAsync(
            Guid originServerId,
            string fileName,
            string sourceText,
            IReadOnlyList<ScriptSourceFile> openDocuments,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ScriptSourceFile>>([]);
    }
}
