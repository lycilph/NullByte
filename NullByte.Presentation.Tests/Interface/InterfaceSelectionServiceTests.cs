using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests.Interface;

public sealed class InterfaceSelectionServiceTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    private static HardwareView UnlockedHardware => new(
        ["kestrel-ix"],
        [PresentationUnlockIds.EnhancedInterface]);

    [Fact]
    public void Constructor_StoredEnhancedWithUnlock_StartsEnhanced()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings { Interface = InterfaceKinds.Enhanced });
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(hardware: UnlockedHardware));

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
    public void Constructor_StoredEnhancedWithoutUnlock_FallsBackToClassicAndNormalizesSettings()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings { Interface = InterfaceKinds.Enhanced });
        var game = new FakeGame();

        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());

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

        game.Publish(FakeGame.CreateView(hardware: UnlockedHardware));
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
        first.Publish(FakeGame.CreateView(hardware: UnlockedHardware));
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

        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
        Assert.Equal(InterfaceKind.Classic, selection.StoredPreference);
        Assert.False(selection.IsEnhancedUnlocked);
        Assert.Equal(InterfaceKinds.Classic, settings.Load().Interface);
        Assert.Equal([InterfaceKind.Classic], changes);

        var unlocked = new FakeGame();
        unlocked.Publish(FakeGame.CreateView(hardware: UnlockedHardware));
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
        game.Publish(FakeGame.CreateView(hardware: UnlockedHardware));

        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());
        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);

        var result = await selection.SelectAsync(InterfaceKind.Enhanced, TestCancellation);

        Assert.True(result.IsSuccess);
        Assert.Equal(InterfaceKinds.Enhanced, settings.Load().Interface);
    }
}
