using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Views;
using NullByte.ScriptApi;
using NullByte.Scripting.Adapters;
using System.Reactive.Linq;

namespace NullByte.Scripting.Tests;

public sealed class ScriptAdapterCapabilityTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Adapter_AllSubApiReadsAndMutations_RequireUnlockIdsAtBoundary()
    {
        var game = new LockedGameView();
        var adapter = new ScriptApiAdapter(
            game,
            Actor.Script("script-1"),
            _ => { },
            Cancellation,
            new OperationWaiter(game));

        AssertUnlockRequired(() => _ = adapter.Player.Money);
        await AssertUnlockRequiredAsync(() => adapter.Player.GetSkillsAsync());
        await AssertUnlockRequiredAsync(() => adapter.Server.GetServerMaxRamAsync());
        await AssertUnlockRequiredAsync(() => adapter.Server.GetServerUsedRamAsync());
        await AssertUnlockRequiredAsync(() => adapter.Network.ScanAsync());
        await AssertUnlockRequiredAsync(() => adapter.Files.ListAsync());
        await AssertUnlockRequiredAsync(() => adapter.Files.ReadAsync("a.txt"));
        await AssertUnlockRequiredAsync(() => adapter.Files.WriteAsync("a.txt", "data"));
        await AssertUnlockRequiredAsync(() => adapter.Files.DeleteAsync("a.txt"));
        await AssertUnlockRequiredAsync(() => adapter.Files.MoveAsync("a.txt", "b.txt"));
        await AssertUnlockRequiredAsync(() => adapter.Files.CopyAsync("home", "home", ["a.txt"]));
        await AssertUnlockRequiredAsync(() => adapter.Botnet.NumberOfNodesAsync());
        await AssertUnlockRequiredAsync(() => adapter.Cloud.GetServersAsync());
        await AssertUnlockRequiredAsync(() => adapter.Cloud.GetServerAsync("cloud"));
        await AssertUnlockRequiredAsync(() => adapter.Cloud.GetServerCostAsync());
        await AssertUnlockRequiredAsync(() => adapter.Cloud.GetUpgradeCostAsync("cloud"));
        await AssertUnlockRequiredAsync(() => adapter.Activities.GetStatusAsync());
        await AssertUnlockRequiredAsync(() => adapter.Activities.GetCrimeChanceAsync("shoplift"));
        await AssertUnlockRequiredAsync(() => adapter.Activities.GetCompaniesAsync());
        await AssertUnlockRequiredAsync(() => adapter.Activities.WorkAsync("pixelworks"));
        await AssertUnlockRequiredAsync(() => adapter.Activities.StudyAsync("algorithms"));
        await AssertUnlockRequiredAsync(() => adapter.Activities.TrainAsync("strength"));
        await AssertUnlockRequiredAsync(() => adapter.Activities.CrimeAsync("shoplift"));
        await AssertUnlockRequiredAsync(() => adapter.Factions.GetFactionsAsync());
        await AssertUnlockRequiredAsync(() => adapter.Factions.GetInfoAsync("test-lab"));
        await AssertUnlockRequiredAsync(() => adapter.Augmentations.GetAugmentationsAsync());
        await AssertUnlockRequiredAsync(() => adapter.Augmentations.GetInfoAsync("test-augmentation"));
        await AssertUnlockRequiredAsync(() => adapter.Process.PsAsync());
        await AssertUnlockRequiredAsync(() => adapter.Process.RunAsync("child.cs"));
        AssertUnlockRequired(() => adapter.Process.Kill(1));
        AssertUnlockRequired(() => adapter.Process.KillAll());
    }

    private static void AssertUnlockRequired(Action action)
    {
        var exception = Assert.Throws<ScriptApiException>(action);
        Assert.Equal("unlock-required", exception.Code);
    }

    private static async Task AssertUnlockRequiredAsync(Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<ScriptApiException>(action);
        Assert.Equal("unlock-required", exception.Code);
    }

    private sealed class LockedGameView : IGame
    {
        public GameView Current { get; } = new(
            new PlayerView(0m, "home", "home", string.Empty, 1, 0d),
            new OperationsView([]),
            new UnlocksView([]),
            new NarrativeView([]),
            Mode: GameMode.Tutorial);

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
