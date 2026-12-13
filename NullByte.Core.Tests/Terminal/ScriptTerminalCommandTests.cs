using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Lifecycle;
using NullByte.Core.Scripting;
using NullByte.Core.Terminal;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using System.Threading.Channels;

namespace NullByte.Core.Tests.Terminal;

public sealed class ScriptTerminalCommandTests
{
    [Fact]
    public async Task Run_WithThreadsAndWorkingDirectory_ResolvesPathAndStartsViaLauncher()
    {
        var launcher = new StubScriptLauncher();
        await using var harness = CreateHarness(launcher);

        _ = harness.Dispatcher.Dispatch("cd tools");
        _ = harness.Dispatcher.Dispatch("run a.cx -t 2 hello world");

        var line = await harness.NextOutputAsync();
        Assert.StartsWith("Running tools/a.cx (PID 7).", line);
        var start = Assert.Single(launcher.Starts);
        Assert.Equal("home", start.Hostname);
        Assert.Equal("tools/a.cx", start.Filename);
        Assert.Equal(["hello", "world"], start.Args);
        Assert.Equal(2, start.Threads);
    }

    [Fact]
    public async Task Run_WithInvalidThreadCount_ShowsUsageWithoutStarting()
    {
        var launcher = new StubScriptLauncher();
        await using var harness = CreateHarness(launcher);

        var result = harness.Dispatcher.Dispatch("run a.cx -t nope");

        Assert.Contains(result.Output, entry => entry.Text == "Usage: run <filename> [-t <threads>] [args...]");
        Assert.Empty(launcher.Starts);
    }

    [Fact]
    public async Task Mem_WithThreads_ReportsScaledRamCost()
    {
        var launcher = new StubScriptLauncher();
        await using var harness = CreateHarness(launcher);

        _ = harness.Dispatcher.Dispatch("mem a.cx -t 2");

        var line = await harness.NextOutputAsync();
        Assert.StartsWith("This script requires ", line);
        Assert.Contains("GB of RAM to run for 2 thread(s)", line);
        Assert.Equal("a.cx", launcher.Measured.Single().Filename);
    }

    [Fact]
    public async Task FreeAndPs_ReportLauncherMemoryAndProcessesForCurrentServer()
    {
        var launcher = new StubScriptLauncher();
        await using var harness = CreateHarness(launcher);

        _ = harness.Dispatcher.Dispatch("free");
        Assert.StartsWith("Total:", await harness.NextOutputAsync());
        Assert.StartsWith("Used:", await harness.NextOutputAsync());
        Assert.StartsWith("Available:", await harness.NextOutputAsync());

        _ = harness.Dispatcher.Dispatch("ps");
        Assert.Equal("Scripts running on home:", await harness.NextOutputAsync());
        await harness.NextOutputAsync(); // header row
        var row = await harness.NextOutputAsync();
        Assert.Contains("tools/a.cx", row);
        Assert.Contains("Running", row);
    }

    [Fact]
    public async Task KillAndKillAll_DelegateToLauncherAndReportOutcome()
    {
        var launcher = new StubScriptLauncher();
        await using var harness = CreateHarness(launcher);

        var kill = harness.Dispatcher.Dispatch("kill 7");
        Assert.Contains(kill.Output, entry => entry.Text == "Killing process 7... True");
        Assert.Contains(7, launcher.Killed);

        var invalid = harness.Dispatcher.Dispatch("kill abc");
        Assert.Contains(invalid.Output, entry => entry.Text == "Not a valid pid: [abc]");

        var killAll = harness.Dispatcher.Dispatch("killall");
        Assert.Contains(killAll.Output, entry => entry.Text == "Killing all processes... [2 processes killed]");
        Assert.True(launcher.KillAllCalled);
    }

    [Fact]
    public void CreateDefault_RegistersScriptCommands()
    {
        var registry = CommandRegistryFactory.CreateDefault(new NoOpApplicationLifetime());

        foreach (var name in new[] { "run", "mem", "free", "ps", "kill", "killall" })
            Assert.True(registry.TryGetCommand(name, out _), $"Expected command '{name}' to be registered.");
    }

    private static Harness CreateHarness(StubScriptLauncher launcher)
    {
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, hasRootAccess: true);
        var network = new Network();
        network.AddServer(home);
        var state = new GameState(new Player(0, home.Id), network, DateTimeOffset.UnixEpoch);
        state.FileSystem.WriteFile(home.Id, "tools/a.cx", "nb.Print(1);");

        var handlers = new CommandHandlerRegistry();
        handlers.Register<FileOperationCommand, FileOperationResult>(new FileOperationCommandHandler());
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetPlayerProfileQueryHandler());
        queries.Register(new GetServerDetailsQueryHandler());

        var game = new Game(
            state, handlers, AllowAllActorPolicy.Instance,
            queryHandlers: queries,
            activityCatalog: ActivityCatalog.Empty);
        var registry = CommandRegistryFactory.CreateDefault(new NoOpApplicationLifetime(), launcher);
        var dispatcher = new CommandDispatcher(game, registry);
        return new Harness(game, dispatcher);
    }

    private sealed class Harness : IAsyncDisposable
    {
        private readonly Game game;
        private readonly Channel<string> output = Channel.CreateUnbounded<string>();

        public Harness(Game game, CommandDispatcher dispatcher)
        {
            this.game = game;
            Dispatcher = dispatcher;
            Dispatcher.OutputProduced += entry => output.Writer.TryWrite(entry.Text);
        }

        public CommandDispatcher Dispatcher { get; }

        public async Task<string> NextOutputAsync()
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            return await output.Reader.ReadAsync(timeout.Token);
        }

        public async ValueTask DisposeAsync()
        {
            Dispatcher.Dispose();
            await game.DisposeAsync();
        }
    }

    private sealed class StubScriptLauncher : IScriptLauncher
    {
        public List<(string Hostname, string Filename, IReadOnlyList<string> Args, int Threads)> Starts { get; } = [];
        public List<(string Hostname, string Filename)> Measured { get; } = [];
        public List<int> Killed { get; } = [];
        public bool KillAllCalled { get; private set; }

        public event Action<ScriptProcessInfo>? ProcessStarted { add { } remove { } }
        public event Action<ScriptProcessInfo>? ProcessCompleted { add { } remove { } }
        public event Action<ScriptProcessInfo, Exception>? ProcessFailed { add { } remove { } }
        public event Action<ScriptProcessInfo>? ProcessTerminated { add { } remove { } }
        public event Action<int, string>? ProcessOutput { add { } remove { } }

        public Task<ScriptStartResult> StartAsync(string hostname, string filename, IReadOnlyList<string> args, int threads, CancellationToken cancellationToken = default)
        {
            Starts.Add((hostname, filename, args, threads));
            return Task.FromResult(ScriptStartResult.Success(7));
        }

        public Task<ScriptRamResult> MeasureRamAsync(string hostname, string filename, CancellationToken cancellationToken = default)
        {
            Measured.Add((hostname, filename));
            return Task.FromResult(ScriptRamResult.Success(2.5));
        }

        public Task<ScriptRamResult> MeasureRamForSourceAsync(string? hostname, string filename, string source, CancellationToken cancellationToken = default) =>
            Task.FromResult(ScriptRamResult.Failure("Not used in terminal tests."));

        public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) =>
        [
            new ScriptProcessInfo(7, "tools/a.cx", ["x"], 2, hostname, ScriptProcessState.Running, 5.0),
        ];

        public bool Kill(int pid)
        {
            Killed.Add(pid);
            return true;
        }

        public int KillAll()
        {
            KillAllCalled = true;
            return 2;
        }

        public bool ScriptRunning(string filename, string hostname) => false;

        public Task<double> GetScriptRamAsync(string filename, string hostname, CancellationToken cancellationToken = default) =>
            Task.FromResult(0d);

        public double GetUsedRam(string hostname) => 3.5;

        public double GetUsedRam(Guid serverId) => 3.5;
    }

    private sealed class NoOpApplicationLifetime : IApplicationLifetime
    {
        public void RequestShutdown() { }
    }
}
