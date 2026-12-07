using System.IO;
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
        service.Start();
        await statusUpdated.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(savedAt, service.LastAutosaveAt);
        Assert.Null(service.LastError);
        Assert.Equal(1, coordinator.ListCallCount);
    }

    [Fact]
    public async Task AutosaveFailure_DoesNotStopLaterAttempts()
    {
        var secondAttempt = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var coordinator = new FakeSaveCoordinator([]) { FailFirstAutosave = true };
        await using var service = new AutosaveService(coordinator, TimeSpan.FromMilliseconds(20));
        service.StatusChanged += (_, _) =>
        {
            if (!service.IsSaving && service.LastAutosaveAt is not null)
                secondAttempt.TrySetResult();
        };

        service.Start();
        await secondAttempt.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(coordinator.AutosaveCallCount >= 2);
        Assert.Null(service.LastError);
        Assert.NotNull(service.LastAutosaveAt);
    }

    [Fact]
    public async Task StatusChangedSubscriberFailure_DoesNotStopAutosaves()
    {
        var savedAt = DateTimeOffset.Parse("2026-12-01T10:30:00Z");
        var coordinator = new FakeSaveCoordinator(
            [new GameSaveSlotInfo(GameSaveSlotNames.Autosave, savedAt, TimeSpan.FromHours(2), true)]);
        await using var service = new AutosaveService(coordinator, TimeSpan.FromMilliseconds(20));
        var autosaveCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.StatusChanged += (_, _) => throw new InvalidOperationException("Subscriber failure.");
        service.StatusChanged += (_, _) =>
        {
            if (!service.IsSaving && coordinator.AutosaveCallCount > 0 &&
                service.LastAutosaveAt is { } lastAutosaveAt && lastAutosaveAt > savedAt)
            {
                autosaveCompleted.TrySetResult();
            }
        };

        service.Start();
        await autosaveCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(coordinator.AutosaveCallCount > 0);
        Assert.True(service.LastAutosaveAt is { } lastAutosaveAt && lastAutosaveAt > savedAt);
        Assert.Null(service.LastError);
    }

    [Fact]
    public void DefaultInterval_IsFiveMinutes() =>
        Assert.Equal(TimeSpan.FromMinutes(5), AutosaveService.DefaultInterval);

    private sealed class FakeSaveCoordinator(IReadOnlyList<GameSaveSlotInfo> slots) : IGameSaveCoordinator
    {
        private int autosaveCallCount;

        public int ListCallCount { get; private set; }
        public int AutosaveCallCount => Volatile.Read(ref autosaveCallCount);
        public bool FailFirstAutosave { get; init; }

        public Task SaveAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task AutosaveAsync(CancellationToken cancellationToken = default)
        {
            var call = Interlocked.Increment(ref autosaveCallCount);
            if (FailFirstAutosave && call == 1)
                throw new IOException("Temporary storage failure.");
            return Task.CompletedTask;
        }

        public Task LoadAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(CancellationToken cancellationToken = default)
        {
            ListCallCount++;
            return Task.FromResult(slots);
        }

        public Task DeleteAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
