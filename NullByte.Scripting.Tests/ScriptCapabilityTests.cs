using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.ScriptApi;
using NullByte.Scripting.Adapters;
using NullByte.Scripting.Tests.Infrastructure;
using System.Reactive.Concurrency;
using System.Reactive.Linq;

namespace NullByte.Scripting.Tests;

public sealed class ScriptCapabilityTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RunAsync_RecordScriptStartedRunsBeforeCodeAndFirstScriptCanUseUnlockedApis()
    {
        var time = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            TestSetup.Starter with { RandomSeed = 0, Mode = ProgressionMode.Tutorial },
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 1024,
                MaxBatchSize = 32
            },
            time,
            TaskPoolScheduler.Default);
        var started = new TaskCompletionSource<ScriptStarted>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = runtime.Events.OfType<ScriptStarted>()
            .Subscribe(gameEvent => started.TrySetResult(gameEvent));
        var host = new ScriptHost(runtime);
        var output = new List<string>();
        const string source = """
            using NullByte.ScriptApi;

            var state = await nb.Botnet.GetStateAsync();
            nb.Print($"BOTNET:{state.ProductionPerSecond}");
            """;

        var result = await host.RunAsync(
            "script-first",
            source,
            output.Add,
            TestCancellation,
            "home",
            "scripts/first.cs");

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(["BOTNET:0"], output);
        var startedEvent = await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        Assert.Equal("home", startedEvent.Hostname);
        Assert.Equal("scripts/first.cs", startedEvent.Filename);
        Assert.Equal(1, startedEvent.Threads);
        Assert.Equal(0d, startedEvent.RamCost);
        Assert.Contains(UnlockIds.BotnetInspect, runtime.Current.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.ScriptsInspect, runtime.Current.Unlocks.Unlocked);
    }

    [Fact]
    public async Task RunAsync_GetPlayerWithoutPlayerProfile_ThrowsScriptApiExceptionWithUnlockRequired()
    {
        using var runtime = new GameRuntime(
            TestSetup.Starter with { RandomSeed = 0, Mode = ProgressionMode.Tutorial },
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 1024,
                MaxBatchSize = 32
            },
            new FakeTimeProvider(),
            TaskPoolScheduler.Default);
        var host = new ScriptHost(runtime);
        var output = new List<string>();
        const string source = """
            using NullByte.ScriptApi;

            try
            {
                await nb.GetPlayerAsync();
            }
            catch (ScriptApiException exception)
            {
                nb.Print(exception.Code);
            }
            """;

        var result = await host.RunAsync(
            "script-profile-locked",
            source,
            output.Add,
            TestCancellation,
            "home",
            "profile.cs");

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(["unlock-required"], output);
    }

    [Fact]
    public async Task Adapter_NonCommandQueries_RequireProfileAndBotnetInspectCapabilities()
    {
        var game = new LockedGameView();
        var adapter = new ScriptApiAdapter(
            game,
            Actor.Script("script-1"),
            _ => { },
            TestCancellation,
            new OperationWaiter(game));

        var profileException = await Assert.ThrowsAsync<ScriptApiException>(
            () => adapter.GetPlayerAsync());
        Assert.Equal("unlock-required", profileException.Code);

        var botnetException = await Assert.ThrowsAsync<ScriptApiException>(
            () => adapter.Botnet.GetStateAsync());
        Assert.Equal("unlock-required", botnetException.Code);
    }

    private sealed class LockedGameView : IGame
    {
        public GameView Current { get; } = new(
            new PlayerView(0m, "home", "home", string.Empty, 1, 0d),
            new OperationsView([]),
            new UnlocksView([]),
            new NarrativeView([]),
            Mode: ProgressionMode.Tutorial);

        public IObservable<GameView> Views => Observable.Empty<GameView>();

        public IObservable<GameEvent> Events => Observable.Empty<GameEvent>();

        public GameClock Clock => GameClock.Start;

        public Task<CommandResult<TResult>> SendAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Commands must not be sent when capability is missing.");

        public Task<TResult> QueryAsync<TResult>(
            IQuery<TResult> query,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Queries must not be sent when capability is missing.");
    }
}
