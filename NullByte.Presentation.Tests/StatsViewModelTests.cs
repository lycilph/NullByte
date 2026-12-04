using NullByte.Core.GameSessions;
using NullByte.Core.Time;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class StatsViewModelTests
{
    [Fact]
    public async Task LoadAsync_SessionSnapshotIsAvailable_ProjectsMoneyAndServerCount()
    {
        var session = new StubGameSession(new GameSessionSnapshot(
            DateTimeOffset.UtcNow,
            1234.5m,
            7,
            TimeSpan.Zero,
            GameClockState.Running,
            1));
        var viewModel = new StatsViewModel(session);

        await viewModel.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("$1,234.5", viewModel.MoneyDisplay);
        Assert.Equal(7, viewModel.ServerCount);
    }

    private sealed class StubGameSession(GameSessionSnapshot snapshot) : IGameSession
    {
        public Task StartNewGameAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ResetAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PauseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ResumeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetSpeedMultiplierAsync(double multiplier, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<GameSessionSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) => Task.FromResult(snapshot);
        public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
