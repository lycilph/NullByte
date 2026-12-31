using NullByte.Presentation.Application.Composition;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Application.Theme;
using NullByte.Presentation.Interfaces.Classic.ViewModels;
using NullByte.Presentation.Interfaces.Enhanced.Editor;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Startup;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests.Composition;

public sealed class ApplicationCompositionTests
{
    [Fact]
    public async Task InitializeAsync_AttachesBothRetainedRootsAndRegistersEnhancedDialogView()
    {
        using var directory = new TemporaryDirectory();
        var settings = CreateSettings(directory);
        var dialogs = new FakeDialogService();
        var composition = new ApplicationComposition(
            new StartupViewModel(startWithAnimation: false),
            settings,
            new ImmediateDispatcher(),
            initialInterfacePreference: InterfaceKinds.Classic,
            saveDirectory: directory.Path,
            dialogService: dialogs);
        try
        {
            await composition.InitializeAsync(TestContext.Current.CancellationToken);

            Assert.True(composition.IsInitialized);
            var classic = Assert.IsType<ClassicShellViewModel>(composition.Host.ClassicRoot);
            var enhanced = Assert.IsType<EnhancedShellViewModel>(composition.Host.EnhancedRoot);
            Assert.Same(classic, composition.Host.ActiveRoot);
            Assert.Equal(InterfaceKind.Classic, composition.Host.ActiveInterface);
            Assert.True(dialogs.ViewFactories.ContainsKey(typeof(EditorShortcutsDialogViewModel)));
            Assert.True(await composition.ConfirmShutdownAsync());
            Assert.Null(await composition.ShutdownAutosaveAsync());
        }
        finally
        {
            composition.Dispose();
        }

        Assert.Null(composition.Host.ClassicRoot);
        Assert.Null(composition.Host.EnhancedRoot);
        Assert.Empty(dialogs.ViewFactories);
    }

    [Fact]
    public async Task InitializeAsync_WhenCanceled_LeavesPresentationUnattached()
    {
        using var directory = new TemporaryDirectory();
        var settings = CreateSettings(directory);
        var dialogs = new FakeDialogService();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var composition = new ApplicationComposition(
            new StartupViewModel(startWithAnimation: false),
            settings,
            new ImmediateDispatcher(),
            initialInterfacePreference: InterfaceKinds.Classic,
            saveDirectory: directory.Path,
            dialogService: dialogs);
        try
        {
            await composition.InitializeAsync(cancellation.Token);

            Assert.False(composition.IsInitialized);
            Assert.Null(composition.Host.ClassicRoot);
            Assert.Null(composition.Host.EnhancedRoot);
            Assert.Empty(dialogs.ViewFactories);
        }
        finally
        {
            composition.Dispose();
        }
    }

    [Fact]
    public async Task Constructor_WithEnhancedPreference_AppliesInterfaceBeforeInitialization()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings
        {
            Interface = InterfaceKinds.Enhanced,
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = false
        });
        var composition = new ApplicationComposition(
            new StartupViewModel(startWithAnimation: false),
            settings,
            new ImmediateDispatcher(),
            initialInterfacePreference: InterfaceKinds.Enhanced,
            saveDirectory: directory.Path,
            dialogService: new FakeDialogService());
        try
        {
            Assert.Equal(InterfaceKind.Enhanced, composition.Host.ActiveInterface);

            await composition.InitializeAsync(TestContext.Current.CancellationToken);

            Assert.Equal(InterfaceKind.Classic, composition.Host.ActiveInterface);
        }
        finally
        {
            composition.Dispose();
        }
    }

    [Fact]
    public async Task Theme_IsAppliedFromSettingsAndFollowsUpdates()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings
        {
            Theme = ThemeKinds.Light,
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = false
        });
        var composition = new ApplicationComposition(
            new StartupViewModel(startWithAnimation: false),
            settings,
            new ImmediateDispatcher(),
            initialInterfacePreference: InterfaceKinds.Classic,
            saveDirectory: directory.Path,
            dialogService: new FakeDialogService());
        try
        {
            Assert.Equal(AppTheme.Light, composition.Host.ActiveTheme);

            await settings.SetThemeAsync(AppTheme.Dark);

            Assert.Equal(AppTheme.Dark, composition.Host.ActiveTheme);

            await settings.SetThemeAsync(AppTheme.Light);

            Assert.Equal(AppTheme.Light, composition.Host.ActiveTheme);
        }
        finally
        {
            composition.Dispose();
        }
    }

    private static SettingsService CreateSettings(TemporaryDirectory directory)
    {
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings
        {
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = false
        });
        return settings;
    }
}
