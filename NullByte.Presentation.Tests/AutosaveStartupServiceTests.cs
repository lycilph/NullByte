using System.IO;
using NullByte.Services;

namespace NullByte.Presentation.Tests;

public sealed class AutosaveStartupServiceTests
{
    [Fact]
    public async Task RestoreAsync_WhenAutosaveExists_LoadsAutosave()
    {
        var coordinator = new FakeSaveCoordinator(
            [new GameSaveSlotInfo(GameSaveSlotNames.Autosave, DateTimeOffset.UtcNow, TimeSpan.Zero, true)]);
        var service = new AutosaveStartupService(coordinator);

        var result = await service.RestoreAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Restored);
        Assert.Null(result.Error);
        Assert.Equal(GameSaveSlotNames.Autosave, coordinator.LoadedSlot);
    }

    [Fact]
    public async Task RestoreAsync_WhenAutosaveDoesNotExist_LeavesNewGameActive()
    {
        var coordinator = new FakeSaveCoordinator([]);
        var service = new AutosaveStartupService(coordinator);

        var result = await service.RestoreAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Restored);
        Assert.Null(result.Error);
        Assert.Null(coordinator.LoadedSlot);
    }

    [Fact]
    public async Task RestoreAsync_WhenLoadingFails_ReturnsErrorWithoutReplacingSession()
    {
        var expected = new InvalidDataException("Autosave is invalid.");
        var coordinator = new FakeSaveCoordinator(
            [new GameSaveSlotInfo(GameSaveSlotNames.Autosave, DateTimeOffset.UtcNow, TimeSpan.Zero, true)])
        {
            LoadException = expected
        };
        var service = new AutosaveStartupService(coordinator);

        var result = await service.RestoreAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Restored);
        Assert.Same(expected, result.Error);
        Assert.Equal(GameSaveSlotNames.Autosave, coordinator.LoadedSlot);
    }

    private sealed class FakeSaveCoordinator(IReadOnlyList<GameSaveSlotInfo> slots) : IGameSaveCoordinator
    {
        public string? LoadedSlot { get; private set; }
        public Exception? LoadException { get; init; }

        public Task SaveAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AutosaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task LoadAsync(string slotName, CancellationToken cancellationToken = default)
        {
            LoadedSlot = slotName;
            if (LoadException is not null)
                throw LoadException;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(slots);

        public Task DeleteAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
