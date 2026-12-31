using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Application.Theme;

namespace NullByte.Presentation.Tests;

public sealed class InterfaceSelectionServiceTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void Constructor_StoredEnhancedWithUnlock_StartsEnhanced()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings { Interface = InterfaceKinds.Enhanced });
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));

        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());

        Assert.Equal(InterfaceKind.Enhanced, selection.EffectiveInterface);
        Assert.Equal(InterfaceKind.Enhanced, selection.StoredPreference);
        Assert.True(selection.IsEnhancedUnlocked);
        var options = selection.GetOptions();
        Assert.Equal(2, options.Count);
        Assert.True(options.Single(option => option.Kind == InterfaceKind.Enhanced).IsAvailable);
        Assert.True(options.Single(option => option.Kind == InterfaceKind.Enhanced).IsCurrent);
        Assert.Equal(InterfaceKinds.Enhanced, settings.Load().Interface);
    }

    [Fact]
    public async Task Constructor_StoredEnhancedWithoutUnlock_FallsBackToClassicAndNormalizesSettings()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings { Interface = InterfaceKinds.Enhanced });
        var game = new FakeGame();

        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());
        await selection.FlushWritesAsync().WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);

        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
        Assert.Equal(InterfaceKind.Classic, selection.StoredPreference);
        Assert.False(selection.IsEnhancedUnlocked);
        Assert.Equal(InterfaceKinds.Classic, settings.Load().Interface);
        var enhanced = selection.GetOptions().Single(option => option.Kind == InterfaceKind.Enhanced);
        Assert.False(enhanced.IsAvailable);
        Assert.False(enhanced.IsCurrent);
    }

    [Fact]
    public async Task SelectAsync_EnhancedWhenLocked_IsRejectedWithoutChangingSettings()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        var game = new FakeGame();
        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());
        var changes = 0;
        selection.Changed += () => changes++;

        var result = await selection.SelectAsync(InterfaceKind.Enhanced, TestCancellation);

        Assert.False(result.IsSuccess);
        Assert.Contains("Kestrel-IX", result.Message, StringComparison.Ordinal);
        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
        Assert.Equal(InterfaceKind.Classic, selection.StoredPreference);
        Assert.Equal(InterfaceKinds.Classic, settings.Load().Interface);
        Assert.Equal(0, changes);
    }

    [Fact]
    public async Task SelectAsync_WhenUnlocked_PersistsPreferenceAndSwitchesFreely()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        var game = new FakeGame();
        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());
        var changes = new List<InterfaceKind>();
        selection.Changed += () => changes.Add(selection.EffectiveInterface);

        game.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));
        Assert.True(selection.IsEnhancedUnlocked);
        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
        Assert.Single(changes);

        var enhanced = await selection.SelectAsync(InterfaceKind.Enhanced, TestCancellation);
        Assert.True(enhanced.IsSuccess);
        Assert.Equal(InterfaceKind.Enhanced, selection.EffectiveInterface);
        Assert.Equal(InterfaceKinds.Enhanced, settings.Load().Interface);
        Assert.Equal([InterfaceKind.Classic, InterfaceKind.Enhanced], changes);

        var classic = await selection.SelectAsync(InterfaceKind.Classic, TestCancellation);
        Assert.True(classic.IsSuccess);
        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
        Assert.Equal(InterfaceKinds.Classic, settings.Load().Interface);
        Assert.Equal([InterfaceKind.Classic, InterfaceKind.Enhanced, InterfaceKind.Classic], changes);
    }

    [Fact]
    public async Task SessionReplacement_LockedGame_FallsBackToClassicAndNormalizesSettings()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings { Interface = InterfaceKinds.Enhanced });
        var first = new FakeGame();
        first.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));
        using var session = new GameSession(first);
        using var selection = new InterfaceSelectionService(
            session,
            settings,
            new ImmediateDispatcher());
        Assert.Equal(InterfaceKind.Enhanced, selection.EffectiveInterface);
        var changes = new List<InterfaceKind>();
        selection.Changed += () => changes.Add(selection.EffectiveInterface);

        var locked = new FakeGame();
        session.Replace(locked);
        await selection.FlushWritesAsync().WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);

        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
        Assert.Equal(InterfaceKind.Classic, selection.StoredPreference);
        Assert.False(selection.IsEnhancedUnlocked);
        Assert.Equal(InterfaceKinds.Classic, settings.Load().Interface);
        Assert.Equal([InterfaceKind.Classic], changes);

        var unlocked = new FakeGame();
        unlocked.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));
        session.Replace(unlocked);

        Assert.True(selection.IsEnhancedUnlocked);
        Assert.Equal(InterfaceKind.Classic, selection.StoredPreference);
        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
    }

    [Fact]
    public async Task Constructor_InvalidSettingsFile_DefaultsClassicAndAllowsExplicitSwitch()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(path, "not json");
        var settings = new SettingsService(path);
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));

        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());
        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);

        var result = await selection.SelectAsync(InterfaceKind.Enhanced, TestCancellation);

        Assert.True(result.IsSuccess);
        Assert.Equal(InterfaceKinds.Enhanced, settings.Load().Interface);
    }

    [Fact]
    public async Task Views_WhenLockedNormalizesPreference_PersistsOffTheViewCallback()
    {
        var settings = new BlockingSettingsService();
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));
        var dispatcher = new QueuedDispatcher();
        using var selection = new InterfaceSelectionService(
            game,
            settings,
            dispatcher,
            InterfaceKinds.Enhanced);
        Assert.Equal(InterfaceKind.Enhanced, selection.EffectiveInterface);
        Assert.Equal(0, settings.SaveCalls);

        game.Publish(FakeGame.CreateView());
        dispatcher.RunAll();
        await settings.FirstSaveStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);

        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
        Assert.Equal(InterfaceKind.Classic, selection.StoredPreference);
        Assert.Equal(1, settings.SaveCalls);

        settings.ReleaseFirstSave.TrySetResult(null);
        await selection.FlushWritesAsync().WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        Assert.Equal(InterfaceKinds.Classic, settings.SavedPreference);
    }

    [Fact]
    public async Task SelectAsync_WhileNormalizationWritePending_PersistsSelectionAfterEarlierWrite()
    {
        var settings = new BlockingSettingsService();
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));
        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher(),
            InterfaceKinds.Enhanced);

        game.Publish(FakeGame.CreateView());
        await settings.FirstSaveStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        game.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));

        var select = selection.SelectAsync(InterfaceKind.Enhanced, TestCancellation);
        settings.ReleaseFirstSave.TrySetResult(null);
        var result = await select.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        await selection.FlushWritesAsync().WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);

        Assert.True(result.IsSuccess);
        Assert.Equal(InterfaceKind.Enhanced, selection.EffectiveInterface);
        Assert.Equal(2, settings.SaveCalls);
        Assert.Equal(InterfaceKinds.Enhanced, settings.SavedPreference);
    }

    [Fact]
    public async Task SelectAsync_WhenSwitchingOnQueuedDispatcher_RaisesChangedThroughDispatcher()
    {
        var settings = new BlockingSettingsService();
        settings.ReleaseFirstSave.TrySetResult(null);
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));
        var dispatcher = new QueuedDispatcher();
        using var selection = new InterfaceSelectionService(game, settings, dispatcher);
        var changes = 0;
        selection.Changed += () => changes++;

        var result = await selection.SelectAsync(InterfaceKind.Enhanced, TestCancellation);
        Assert.True(result.IsSuccess);
        Assert.Equal(InterfaceKind.Enhanced, selection.EffectiveInterface);
        Assert.Equal(0, changes);

        dispatcher.RunAll();
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task SelectAsync_WhenSettingsWriteFails_RejectsAndKeepsCurrentState()
    {
        var settings = new BlockingSettingsService { ThrowOnSave = true };
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));
        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());

        var result = await selection.SelectAsync(InterfaceKind.Enhanced, TestCancellation);

        Assert.False(result.IsSuccess);
        Assert.Contains("Unable to save interface preference", result.Message, StringComparison.Ordinal);
        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
        Assert.Equal(InterfaceKind.Classic, selection.StoredPreference);
    }

    private sealed class BlockingSettingsService : ISettingsService
    {
        private int saveCalls;
        private string? savedPreference;

        public bool ThrowOnSave { get; init; }

        public int SaveCalls => Volatile.Read(ref saveCalls);

        public string? SavedPreference => Volatile.Read(ref savedPreference);

        public TaskCompletionSource<object?> FirstSaveStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<object?> ReleaseFirstSave { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public PresentationSettings Load() => new();

        public PresentationSettings Update(Func<PresentationSettings, PresentationSettings> update)
        {
            var updated = update(Load());
            Save(updated);
            return updated;
        }

        public AppTheme Theme => AppTheme.Dark;

        public bool AutosaveEnabled => true;

        public bool SaveOnCloseAndLoadOnStart => true;

        public bool SkipStartupAnimation => false;

        public event Action? Changed
        {
            add { }
            remove { }
        }

        public Task SetThemeAsync(AppTheme theme) => Task.CompletedTask;

        public Task SetAutosaveEnabledAsync(bool enabled) => Task.CompletedTask;

        public Task SetSaveOnCloseAndLoadOnStartAsync(bool enabled) => Task.CompletedTask;

        public Task SetSkipStartupAnimationAsync(bool enabled) => Task.CompletedTask;

        public void Save(PresentationSettings settings)
        {
            var call = Interlocked.Increment(ref saveCalls);
            if (ThrowOnSave)
                throw new IOException("Settings write failed.");
            if (call == 1)
            {
                FirstSaveStarted.TrySetResult(null);
                if (!ReleaseFirstSave.Task.Wait(TimeSpan.FromSeconds(5)))
                    throw new TimeoutException("The first settings write was not released.");
            }

            Volatile.Write(ref savedPreference, settings.Interface);
        }
    }
}
