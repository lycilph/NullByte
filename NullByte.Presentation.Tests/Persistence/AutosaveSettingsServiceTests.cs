using NullByte.Presentation.Settings;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests.Persistence;

public sealed class AutosaveSettingsServiceTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Constructor_LoadsPersistedValues()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings
        {
            Interface = InterfaceKinds.Enhanced,
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = false
        });
        using var service = new AutosaveSettingsService(settings, new ImmediateDispatcher());

        Assert.False(service.AutosaveEnabled);
        Assert.False(service.SaveOnCloseAndLoadOnStart);

        var result = await service.SetAutosaveEnabledAsync(true);

        Assert.True(result.IsSuccess);
        var reloaded = settings.Load();
        Assert.True(reloaded.AutosaveEnabled);
        Assert.False(reloaded.SaveOnCloseAndLoadOnStart);
        Assert.Equal(InterfaceKinds.Enhanced, reloaded.Interface);
    }

    [Fact]
    public async Task Setters_PersistIndependentlyAndPreserveInterfacePreference()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings { Interface = InterfaceKinds.Enhanced });
        using var service = new AutosaveSettingsService(settings, new ImmediateDispatcher());
        var changes = 0;
        service.Changed += () => changes++;

        var autosave = await service.SetAutosaveEnabledAsync(false);

        Assert.True(autosave.IsSuccess);
        Assert.False(service.AutosaveEnabled);
        Assert.True(service.SaveOnCloseAndLoadOnStart);
        Assert.Equal(1, changes);
        var afterAutosave = settings.Load();
        Assert.False(afterAutosave.AutosaveEnabled);
        Assert.True(afterAutosave.SaveOnCloseAndLoadOnStart);
        Assert.Equal(InterfaceKinds.Enhanced, afterAutosave.Interface);

        var combined = await service.SetSaveOnCloseAndLoadOnStartAsync(false);

        Assert.True(combined.IsSuccess);
        Assert.False(service.SaveOnCloseAndLoadOnStart);
        Assert.False(service.AutosaveEnabled);
        Assert.Equal(2, changes);
        var afterCombined = settings.Load();
        Assert.False(afterCombined.AutosaveEnabled);
        Assert.False(afterCombined.SaveOnCloseAndLoadOnStart);
        Assert.Equal(InterfaceKinds.Enhanced, afterCombined.Interface);
    }

    [Fact]
    public async Task Setter_WhenPersistFails_RejectsAndKeepsPreviousValue()
    {
        var settings = new FailingSettingsService();
        using var service = new AutosaveSettingsService(settings, new ImmediateDispatcher());

        var result = await service.SetAutosaveEnabledAsync(false);

        Assert.False(result.IsSuccess);
        Assert.Contains("Unable to save autosave settings", result.Message, StringComparison.Ordinal);
        Assert.True(service.AutosaveEnabled);
        Assert.True(service.SaveOnCloseAndLoadOnStart);
        Assert.Equal(0, settings.SaveCalls);
    }

    [Fact]
    public async Task Setter_WhenValueUnchanged_DoesNotWriteOrRaiseChanged()
    {
        var settings = new FailingSettingsService();
        using var service = new AutosaveSettingsService(settings, new ImmediateDispatcher());
        var changes = 0;
        service.Changed += () => changes++;

        var result = await service.SetAutosaveEnabledAsync(true).WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, settings.UpdateCalls);
        Assert.Equal(0, changes);
    }

    private sealed class FailingSettingsService : ISettingsService
    {
        public int SaveCalls { get; private set; }

        public int UpdateCalls { get; private set; }

        public PresentationSettings Load() => new();

        public void Save(PresentationSettings settings)
        {
            SaveCalls++;
            throw new IOException("Settings are read-only.");
        }

        public PresentationSettings Update(Func<PresentationSettings, PresentationSettings> update)
        {
            UpdateCalls++;
            throw new IOException("Settings are read-only.");
        }
    }
}
