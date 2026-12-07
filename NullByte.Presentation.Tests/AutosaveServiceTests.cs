using NullByte.Core.Persistence;
using NullByte.Services;

namespace NullByte.Presentation.Tests;

public sealed class AutosaveServiceTests
{
    [Fact]
    public async Task Start_RestoresLastAutosaveTimestampFromExistingSlot()
    {
        var savedAt = DateTimeOffset.Parse("2026-12-01T10:30:00Z");
        var coordinator = new FakeSaveCoordinator(
            [new GameSaveSlotInfo(GameSaveSlotNames.Autosave, savedAt, TimeSpan.FromHours(2), true)]);
        await using var service = new AutosaveService(coordinator, TimeSpan.FromHours(1));
        var statusUpdated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.StatusChanged += (_, _) => statusUpdated.TrySetResult();

        service.Start();
        await statusUpdated.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.Equal(savedAt, service.LastAutosaveAt);
        Assert.Null(service.LastError);
        Assert.Equal(1, coordinator.ListCallCount);
    }

    [Fact]
    public void DefaultInterval_IsFiveMinutes() =>
        Assert.Equal(TimeSpan.FromMinutes(5), AutosaveService.DefaultInterval);

    private sealed class FakeSaveCoordinator(IReadOnlyList<GameSaveSlotInfo> slots) : IGameSaveCoordinator
    {
        public int ListCallCount { get; private set; }

        public Task SaveAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AutosaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(CancellationToken cancellationToken = default)
        {
            ListCallCount++;
            return Task.FromResult(slots);
        }

        public Task DeleteAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
