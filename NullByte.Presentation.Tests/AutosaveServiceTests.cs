using NullByte.Core.Persistence.Contracts;
using NullByte.Presentation.Services;
using System.IO;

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
    public async Task RestoreAsync_WhenAutosaveExists_LoadsAutosave()
    {
        var coordinator = new FakeSaveCoordinator(
            [new GameSaveSlotInfo(GameSaveSlotNames.Autosave, DateTimeOffset.UtcNow, TimeSpan.Zero, true)]);
        await using var service = new AutosaveService(coordinator);

        var result = await service.RestoreAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Restored);
        Assert.Null(result.Error);
        Assert.Equal(GameSaveSlotNames.Autosave, coordinator.LoadedSlot);
    }

    [Fact]
    public async Task RestoreAsync_WhenAutosaveDoesNotExist_LeavesNewGameActive()
    {
        var coordinator = new FakeSaveCoordinator([]);
        await using var service = new AutosaveService(coordinator);

        var result = await service.RestoreAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Restored);
        Assert.Null(result.Error);
        Assert.Null(coordinator.LoadedSlot);
    }

    [Fact]
    public async Task RestoreAsync_WhenLoadingFails_ReturnsErrorWithoutReplacingSession()
    {
        var expected = new IOException("Autosave is invalid.");
        var coordinator = new FakeSaveCoordinator(
            [new GameSaveSlotInfo(GameSaveSlotNames.Autosave, DateTimeOffset.UtcNow, TimeSpan.Zero, true)])
        {
            LoadException = expected
        };
        await using var service = new AutosaveService(coordinator);

        var result = await service.RestoreAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Restored);
        Assert.Same(expected, result.Error);
        Assert.Equal(GameSaveSlotNames.Autosave, coordinator.LoadedSlot);
    }

    [Fact]
    public async Task DisposeAsync_PerformsFinalAutosave()
    {
        var coordinator = new FakeSaveCoordinator([]);
        var service = new AutosaveService(coordinator, TimeSpan.FromHours(1));
        service.Start();
        await coordinator.ListCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);

        await service.DisposeAsync();

        Assert.Equal(1, coordinator.AutosaveCallCount);
        Assert.NotNull(service.LastAutosaveAt);
        Assert.False(service.IsSaving);
    }

    [Fact]
    public async Task DisposeAsync_WaitsForPeriodicAutosaveBeforeFinalAutosave()
    {
        var firstSaveStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirstSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var coordinator = new FakeSaveCoordinator([])
        {
            BeforeAutosave = async call =>
            {
                if (call == 1)
                {
                    firstSaveStarted.TrySetResult();
                    await releaseFirstSave.Task;
                }
            }
        };
        var service = new AutosaveService(coordinator, TimeSpan.FromMilliseconds(20));
        service.Start();
        await firstSaveStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        var disposal = service.DisposeAsync().AsTask();
        Assert.False(disposal.IsCompleted);
        releaseFirstSave.TrySetResult();
        await disposal.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, coordinator.AutosaveCallCount);
    }

    [Fact]
    public async Task Start_WhenBothAutomaticSaveOptionsAreDisabled_DoesNotAutosave()
    {
        var coordinator = new FakeSaveCoordinator([]);
        var service = new AutosaveService(coordinator, TimeSpan.FromMilliseconds(10));
        service.Start(enablePeriodicAutosave: false, saveOnShutdown: false);
        await coordinator.ListCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);

        await service.DisposeAsync();

        Assert.Equal(0, coordinator.AutosaveCallCount);
    }

    [Fact]
    public async Task DisposeAsync_WhenPeriodicAutosaveIsDisabledAndShutdownSaveIsEnabled_PerformsFinalSave()
    {
        var coordinator = new FakeSaveCoordinator([]);
        var service = new AutosaveService(coordinator, TimeSpan.FromMilliseconds(10));
        service.Start(enablePeriodicAutosave: false, saveOnShutdown: true);
        await coordinator.ListCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);

        await service.DisposeAsync();

        Assert.Equal(1, coordinator.AutosaveCallCount);
    }

    [Fact]
    public async Task DisposeAsync_WhenPeriodicAutosaveIsEnabledAndShutdownSaveIsDisabled_DoesNotAddFinalSave()
    {
        var firstSaveStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirstSave = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var coordinator = new FakeSaveCoordinator([])
        {
            BeforeAutosave = async _ =>
            {
                firstSaveStarted.TrySetResult();
                await releaseFirstSave.Task;
            }
        };
        var service = new AutosaveService(coordinator, TimeSpan.FromMilliseconds(10));
        service.Start(enablePeriodicAutosave: true, saveOnShutdown: false);
        await firstSaveStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        var disposal = service.DisposeAsync().AsTask();
        releaseFirstSave.TrySetResult();
        await disposal.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, coordinator.AutosaveCallCount);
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
    public async Task Configure_AfterFailedStartupRestore_KeepsAutomaticWritesDisabled()
    {
        var coordinator = new FakeSaveCoordinator(
            [new GameSaveSlotInfo(GameSaveSlotNames.Autosave, DateTimeOffset.UtcNow, TimeSpan.Zero, true)])
        {
            LoadException = new IOException("Autosave is invalid.")
        };
        var service = new AutosaveService(coordinator, TimeSpan.FromMilliseconds(10));

        var restore = await service.RestoreAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(restore.Error);

        service.Start(enablePeriodicAutosave: false, saveOnShutdown: false);
        service.Configure(enablePeriodicAutosave: true, saveOnShutdown: true);
        await coordinator.ListCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);
        await service.DisposeAsync();

        Assert.Equal(0, coordinator.AutosaveCallCount);
    }

    [Fact]
    public async Task Configure_WhenPeriodicAutosaveIsDisabled_StopsFuturePeriodicSaves()
    {
        var coordinator = new FakeSaveCoordinator([]);
        var service = new AutosaveService(coordinator, TimeSpan.FromMilliseconds(30));
        service.Start(enablePeriodicAutosave: true, saveOnShutdown: false);
        await coordinator.ListCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);

        service.Configure(enablePeriodicAutosave: false, saveOnShutdown: false);
        await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);

        Assert.Equal(0, coordinator.AutosaveCallCount);

        service.Configure(enablePeriodicAutosave: true, saveOnShutdown: false);
        await coordinator.AutosaveCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);
        await service.DisposeAsync();
        Assert.True(coordinator.AutosaveCallCount >= 1);
    }

    [Fact]
    public async Task Configure_WhenShutdownSaveIsDisabled_DoesNotSaveOnDispose()
    {
        var coordinator = new FakeSaveCoordinator([]);
        var service = new AutosaveService(coordinator, TimeSpan.FromHours(1));
        service.Start(enablePeriodicAutosave: false, saveOnShutdown: true);
        await coordinator.ListCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);

        service.Configure(enablePeriodicAutosave: false, saveOnShutdown: false);
        await service.DisposeAsync();

        Assert.Equal(0, coordinator.AutosaveCallCount);
    }

    [Fact]
    public async Task DisposeAsync_WhenFinalAutosaveFails_ExposesShutdownSaveError()
    {
        var expected = new IOException("Disk is full.");
        var coordinator = new FakeSaveCoordinator([]) { AutosaveException = expected };
        var service = new AutosaveService(coordinator, TimeSpan.FromHours(1));
        service.Start(enablePeriodicAutosave: false, saveOnShutdown: true);
        await coordinator.ListCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);

        await service.DisposeAsync();

        Assert.Same(expected, service.ShutdownSaveError);
        Assert.Equal("Disk is full.", service.LastError);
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
        public string? LoadedSlot { get; private set; }
        public Exception? LoadException { get; init; }
        public Exception? AutosaveException { get; init; }
        public TaskCompletionSource AutosaveCompleted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Func<int, Task>? BeforeAutosave { get; init; }
        public TaskCompletionSource ListCompleted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task SaveAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task StartNewGameAsync(NewGameMode mode, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task PrestigeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public async Task AutosaveAsync(CancellationToken cancellationToken = default)
        {
            var call = Interlocked.Increment(ref autosaveCallCount);
            if (BeforeAutosave is not null)
                await BeforeAutosave(call);
            if (FailFirstAutosave && call == 1)
                throw new IOException("Temporary storage failure.");
            if (AutosaveException is not null)
                throw AutosaveException;
            AutosaveCompleted.TrySetResult();
        }

        public Task LoadAsync(string slotName, CancellationToken cancellationToken = default)
        {
            LoadedSlot = slotName;
            if (LoadException is not null)
                throw LoadException;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(CancellationToken cancellationToken = default)
        {
            ListCallCount++;
            ListCompleted.TrySetResult();
            return Task.FromResult(slots);
        }

        public Task DeleteAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
