using NullByte.Core.GameSessions;
using NullByte.Core.Persistence;
using NullByte.Core.Time;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class StatsViewModelTests
{
    [Fact]
    public async Task LoadAsync_SessionSnapshotIsAvailable_ProjectsMoneyServerCountAndElapsedTime()
    {
        var session = new StubGameSession(new GameSessionSnapshot(
            DateTimeOffset.UtcNow,
            1234.5m,
            7,
            new TimeSpan(1, 2, 3),
            GameClockState.Running,
            1));
        var viewModel = new StatsViewModel(session);

        await viewModel.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("$1,234.5", viewModel.MoneyDisplay);
        Assert.Equal(7, viewModel.ServerCount);
        Assert.Equal("01:02:03", viewModel.ElapsedTimeDisplay);
    }

    [Fact]
    public async Task LoadAsync_ElapsedTimeExceedsOneDay_DoesNotWrapHours()
    {
        var session = new StubGameSession(new GameSessionSnapshot(
            DateTimeOffset.UtcNow,
            0m,
            1,
            TimeSpan.FromHours(27) + TimeSpan.FromMinutes(4) + TimeSpan.FromSeconds(5),
            GameClockState.Running,
            1));
        var viewModel = new StatsViewModel(session);

        await viewModel.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("27:04:05", viewModel.ElapsedTimeDisplay);
    }

    private sealed class StubGameSession(GameSessionSnapshot snapshot) : IGameSession
    {
        public Task StartNewGameAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ResetAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PauseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ResumeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetSpeedMultiplierAsync(double multiplier, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<GameSessionSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) => Task.FromResult(snapshot);
        public Task<GameSaveSnapshot> CaptureSaveSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromException<GameSaveSnapshot>(new NotSupportedException());
        public Task RestoreSaveSnapshotAsync(GameSaveSnapshot snapshot, CancellationToken cancellationToken = default) =>
            Task.FromException(new NotSupportedException());
        public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
