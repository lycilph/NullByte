using NullByte.Core.Contracts;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Application.Theme;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;
using System.Threading.Channels;

namespace NullByte.Presentation.Tests.Persistence;

public sealed class AutosaveServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void DefaultInterval_IsFiveMinutes() =>
        Assert.Equal(TimeSpan.FromMinutes(5), AutosaveService.DefaultInterval);

    [Fact]
    public async Task RestoreAsync_WhenLoadOnStartDisabled_CreatesNewGameWithoutReadingSave()
    {
        var saves = new FakeSaveGameService();
        var newGame = new FakeGame();
        var created = 0;

        var result = await AutosaveService.RestoreAsync(
            saves,
            () =>
            {
                created++;
                return newGame;
            },
            loadOnStart: false,
            TestCancellation);

        Assert.Same(newGame, result.Game);
        Assert.False(result.Restored);
        Assert.Null(result.Error);
        Assert.Equal(0, saves.LoadCallCount);
        Assert.Equal(1, created);
    }

    [Fact]
    public async Task RestoreAsync_WhenAutosaveExists_ReturnsRestoredGame()
    {
        var restored = new FakeGame();
        var saves = new FakeSaveGameService { LoadedGame = restored };
        var newGame = new FakeGame();

        var result = await AutosaveService.RestoreAsync(
            saves,
            () => newGame,
            loadOnStart: true,
            TestCancellation);

        Assert.Same(restored, result.Game);
        Assert.True(result.Restored);
        Assert.Null(result.Error);
        Assert.False(result.AutomaticWritesBlocked);
        Assert.Equal(1, saves.LoadCallCount);
        Assert.Equal(SaveGameService.AutosaveSlot, saves.LastLoadSlot);
    }

    [Fact]
    public async Task RestoreAsync_WhenAutosaveMissing_CreatesNewGameWithoutError()
    {
        var newGame = new FakeGame();
        var saves = new FakeSaveGameService
        {
            LoadException = new FileNotFoundException("Autosave was not found.")
        };

        var result = await AutosaveService.RestoreAsync(
            saves,
            () => newGame,
            loadOnStart: true,
            TestCancellation);

        Assert.Same(newGame, result.Game);
        Assert.False(result.Restored);
        Assert.Null(result.Error);
        Assert.False(result.AutomaticWritesBlocked);
    }

    [Fact]
    public async Task RestoreAsync_WhenAutosaveInvalid_PreservesFileAndReportsError()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "autosave.json");
        await File.WriteAllTextAsync(path, "not json", TestCancellation);
        var saves = new SaveGameService(
            directory.Path,
            _ => throw new InvalidOperationException("Invalid saves must not build a runtime."));
        var newGame = new FakeGame();

        var result = await AutosaveService.RestoreAsync(
            saves,
            () => newGame,
            loadOnStart: true,
            TestCancellation);

        Assert.Same(newGame, result.Game);
        Assert.False(result.Restored);
        Assert.NotNull(result.Error);
        Assert.True(result.AutomaticWritesBlocked);
        Assert.Equal("not json", await File.ReadAllTextAsync(path, TestCancellation));
    }

    [Fact]
    public async Task Start_RepeatsEveryFiveMinutesAndSavesToReservedAutosaveSlot()
    {
        var settings = new FakeSettingsService { SaveOnCloseAndLoadOnStart = false };
        var saves = new FakeSaveGameService();
        var delay = new ManualDelay();
        using var service = new AutosaveService(
            saves,
            settings,
            new FakeGame(),
            interval: TimeSpan.FromMinutes(5),
            delayAsync: delay.WaitAsync);

        service.Start();
        var first = await delay.NextAsync(TestCancellation);
        Assert.Equal(TimeSpan.FromMinutes(5), first.Duration);
        first.Complete();
        await saves.SaveCalls.WaitAsync(Timeout, TestCancellation);

        Assert.Equal(1, saves.SaveCallCount);
        Assert.Equal(SaveGameService.AutosaveSlot, saves.LastSaveSlot);

        var second = await delay.NextAsync(TestCancellation);
        Assert.Equal(TimeSpan.FromMinutes(5), second.Duration);
        await service.ShutdownAsync().WaitAsync(Timeout, TestCancellation);
    }

    [Fact]
    public async Task PeriodicFailure_DoesNotStopLaterAttempts()
    {
        var settings = new FakeSettingsService { SaveOnCloseAndLoadOnStart = false };
        var saves = new FakeSaveGameService
        {
            SaveFailure = call => call == 1 ? new IOException("Disk is busy.") : null
        };
        var delay = new ManualDelay();
        using var service = new AutosaveService(saves, settings, new FakeGame(), delayAsync: delay.WaitAsync);

        service.Start();
        var first = await delay.NextAsync(TestCancellation);
        first.Complete();
        await saves.SaveCalls.WaitAsync(Timeout, TestCancellation);

        var second = await delay.NextAsync(TestCancellation);
        second.Complete();
        await saves.SaveCalls.WaitAsync(Timeout, TestCancellation);

        Assert.Equal(2, saves.SaveCallCount);
        await service.ShutdownAsync().WaitAsync(Timeout, TestCancellation);
    }

    [Fact]
    public async Task DisablingAutosave_StopsScheduledAttemptsAndReenablingStartsFreshInterval()
    {
        var settings = new FakeSettingsService { SaveOnCloseAndLoadOnStart = false };
        var saves = new FakeSaveGameService();
        var delay = new ManualDelay();
        using var service = new AutosaveService(saves, settings, new FakeGame(), delayAsync: delay.WaitAsync);

        service.Start();
        var first = await delay.NextAsync(TestCancellation);

        settings.SetAutosaveEnabled(false);
        await first.CancellationObserved.Task.WaitAsync(Timeout, TestCancellation);
        first.Complete();

        settings.SetAutosaveEnabled(true);
        var second = await delay.NextAsync(TestCancellation);
        second.Complete();
        await saves.SaveCalls.WaitAsync(Timeout, TestCancellation);

        Assert.Equal(1, saves.SaveCallCount);
        Assert.NotSame(first, second);
        await service.ShutdownAsync().WaitAsync(Timeout, TestCancellation);
    }

    [Fact]
    public async Task ShutdownAsync_WhenPeriodicSaveInFlight_WaitsThenPerformsFinalSave()
    {
        var settings = new FakeSettingsService { SaveOnCloseAndLoadOnStart = true };
        var saves = new FakeSaveGameService();
        var blocker = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        saves.FirstSaveBlocker = blocker;
        var delay = new ManualDelay();
        using var service = new AutosaveService(saves, settings, new FakeGame(), delayAsync: delay.WaitAsync);

        service.Start();
        var request = await delay.NextAsync(TestCancellation);
        request.Complete();
        await saves.SaveCalls.WaitAsync(Timeout, TestCancellation);

        var shutdown = service.ShutdownAsync();
        Assert.False(shutdown.IsCompleted);

        blocker.SetResult();
        var error = await shutdown.WaitAsync(Timeout, TestCancellation);

        Assert.Null(error);
        Assert.Equal(2, saves.SaveCallCount);
        Assert.Equal(SaveGameService.AutosaveSlot, saves.LastSaveSlot);
    }

    [Fact]
    public async Task ShutdownAsync_WhenPeriodicSaveInFlightAndCloseSaveDisabled_WaitsWithoutSavingAgain()
    {
        var settings = new FakeSettingsService { SaveOnCloseAndLoadOnStart = false };
        var saves = new FakeSaveGameService();
        var blocker = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        saves.FirstSaveBlocker = blocker;
        var delay = new ManualDelay();
        using var service = new AutosaveService(saves, settings, new FakeGame(), delayAsync: delay.WaitAsync);

        service.Start();
        var request = await delay.NextAsync(TestCancellation);
        request.Complete();
        await saves.SaveCalls.WaitAsync(Timeout, TestCancellation);
        settings.SetAutosaveEnabled(false);
        var shutdown = service.ShutdownAsync();
        Assert.False(shutdown.IsCompleted);
        blocker.SetResult();
        await shutdown.WaitAsync(Timeout, TestCancellation);

        Assert.Equal(1, saves.SaveCallCount);
    }

    [Fact]
    public async Task ShutdownAsync_WhenPeriodicDisabledAndCloseSaveEnabled_PerformsOneFinalSave()
    {
        var settings = new FakeSettingsService
        {
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = true
        };
        var saves = new FakeSaveGameService();
        var delay = new ManualDelay();
        using var service = new AutosaveService(saves, settings, new FakeGame(), delayAsync: delay.WaitAsync);

        service.Start();
        var error = await service.ShutdownAsync().WaitAsync(Timeout, TestCancellation);

        Assert.Null(error);
        Assert.Equal(1, saves.SaveCallCount);
        Assert.Equal(0, delay.RequestCount);
    }

    [Fact]
    public async Task ShutdownAsync_WhenCloseSaveDisabled_DoesNotSave()
    {
        var settings = new FakeSettingsService
        {
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = false
        };
        var saves = new FakeSaveGameService();
        var delay = new ManualDelay();
        using var service = new AutosaveService(saves, settings, new FakeGame(), delayAsync: delay.WaitAsync);

        service.Start();
        var error = await service.ShutdownAsync().WaitAsync(Timeout, TestCancellation);

        Assert.Null(error);
        Assert.Equal(0, saves.SaveCallCount);
    }

    [Fact]
    public async Task AutomaticWritesBlocked_SuppressesPeriodicAndCloseSavesDespiteLiveSettings()
    {
        var settings = new FakeSettingsService
        {
            AutosaveEnabled = true,
            SaveOnCloseAndLoadOnStart = true
        };
        var saves = new FakeSaveGameService();
        var delay = new ManualDelay();
        using var service = new AutosaveService(
            saves,
            settings,
            new FakeGame(),
            delayAsync: delay.WaitAsync,
            automaticWritesBlocked: true);

        service.Start();
        settings.SetAutosaveEnabled(false);
        settings.SetAutosaveEnabled(true);
        await Task.Yield();

        Assert.Equal(0, delay.RequestCount);
        var error = await service.ShutdownAsync().WaitAsync(Timeout, TestCancellation);
        Assert.Null(error);
        Assert.Equal(0, saves.SaveCallCount);
    }

    [Fact]
    public async Task ShutdownAsync_WhenFinalSaveFails_ReturnsErrorMessage()
    {
        var settings = new FakeSettingsService
        {
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = true
        };
        var saves = new FakeSaveGameService
        {
            SaveFailure = _ => new IOException("Disk is full.")
        };
        using var service = new AutosaveService(saves, settings, new FakeGame());

        service.Start();
        var error = await service.ShutdownAsync().WaitAsync(Timeout, TestCancellation);

        Assert.Contains("Disk is full.", error, StringComparison.Ordinal);
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public AppTheme Theme { get; set; } = AppTheme.Dark;

        public bool AutosaveEnabled { get; set; } = true;

        public bool SaveOnCloseAndLoadOnStart { get; set; } = true;

        public bool SkipStartupAnimation { get; set; }

        public event Action? Changed;

        public PresentationSettings Load() => new()
        {
            Theme = ThemeKinds.ToPreference(Theme),
            AutosaveEnabled = AutosaveEnabled,
            SaveOnCloseAndLoadOnStart = SaveOnCloseAndLoadOnStart,
            SkipStartupAnimation = SkipStartupAnimation
        };

        public void Save(PresentationSettings settings)
        {
            Theme = ThemeKinds.ParseOrDefault(settings.Theme);
            AutosaveEnabled = settings.AutosaveEnabled;
            SaveOnCloseAndLoadOnStart = settings.SaveOnCloseAndLoadOnStart;
            SkipStartupAnimation = settings.SkipStartupAnimation;
        }

        public PresentationSettings Update(Func<PresentationSettings, PresentationSettings> update)
        {
            var updated = update(Load());
            Save(updated);
            return updated;
        }

        public Task SetThemeAsync(AppTheme theme)
        {
            Theme = theme;
            Changed?.Invoke();
            return Task.CompletedTask;
        }

        public void SetAutosaveEnabled(bool enabled)
        {
            AutosaveEnabled = enabled;
            Changed?.Invoke();
        }

        public Task SetAutosaveEnabledAsync(bool enabled)
        {
            SetAutosaveEnabled(enabled);
            return Task.CompletedTask;
        }

        public Task SetSaveOnCloseAndLoadOnStartAsync(bool enabled)
        {
            SaveOnCloseAndLoadOnStart = enabled;
            Changed?.Invoke();
            return Task.CompletedTask;
        }

        public Task SetSkipStartupAnimationAsync(bool enabled)
        {
            SkipStartupAnimation = enabled;
            Changed?.Invoke();
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSaveGameService : ISaveGameService
    {
        private int saveCallCount;
        private int loadCallCount;

        public SemaphoreSlim SaveCalls { get; } = new(0);

        public int SaveCallCount => Volatile.Read(ref saveCallCount);

        public int LoadCallCount => Volatile.Read(ref loadCallCount);

        public string? LastSaveSlot { get; private set; }

        public string? LastLoadSlot { get; private set; }

        public Func<int, Exception?>? SaveFailure { get; init; }

        public TaskCompletionSource? FirstSaveBlocker { get; set; }

        public IGame? LoadedGame { get; init; }

        public Exception? LoadException { get; init; }

        public async Task SaveAsync(IGame game, string slot, CancellationToken cancellationToken = default)
        {
            var call = Interlocked.Increment(ref saveCallCount);
            LastSaveSlot = slot;
            SaveCalls.Release();
            if (call == 1 && FirstSaveBlocker is not null)
                await FirstSaveBlocker.Task.WaitAsync(cancellationToken);
            if (SaveFailure?.Invoke(call) is { } exception)
                throw exception;
        }

        public Task<IGame> LoadAsync(string slot, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref loadCallCount);
            LastLoadSlot = slot;
            if (LoadException is not null)
                throw LoadException;
            return Task.FromResult(LoadedGame ?? throw new InvalidOperationException("No game to load."));
        }

        public Task LoadAndReplaceAsync(
            string slot,
            Func<IGame, Task> beforeReplace,
            Action<IGame> replace,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task NewGameAndReplaceAsync(
            NullByte.Core.Gameplay.GameMode mode,
            Func<NullByte.Core.Gameplay.GameMode, IGame> createGame,
            Func<IGame, Task> beforeReplace,
            Action<IGame> replace,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<string>> ListSlotsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);
    }

    private sealed class ManualDelay
    {
        private readonly Channel<DelayRequest> requests = Channel.CreateUnbounded<DelayRequest>();
        private int requestCount;

        public int RequestCount => Volatile.Read(ref requestCount);

        public async Task WaitAsync(TimeSpan duration, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref requestCount);
            var request = new DelayRequest(duration);
            await requests.Writer.WriteAsync(request, CancellationToken.None);
            try
            {
                await request.Completion.Task.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                request.CancellationObserved.TrySetResult();
                throw;
            }
        }

        public async Task<DelayRequest> NextAsync(CancellationToken cancellationToken) =>
            await requests.Reader.ReadAsync(cancellationToken);
    }

    private sealed class DelayRequest
    {
        public DelayRequest(TimeSpan duration)
        {
            Duration = duration;
        }

        public TimeSpan Duration { get; }

        public TaskCompletionSource Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource CancellationObserved { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Complete() => Completion.TrySetResult();
    }
}
