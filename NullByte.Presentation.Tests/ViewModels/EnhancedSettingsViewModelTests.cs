using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Progression;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;
using System.IO;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedSettingsViewModelTests
{
    private static HardwareView UnlockedHardware => new(
        ["kestrel-ix"],
        [PresentationUnlockIds.EnhancedInterface]);

    [Fact]
    public async Task Selector_DisabledWithKestrelHintWhileLockedAndSwitchesWhenUnlocked()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        var game = new FakeGame();
        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());
        using var viewModel = new EnhancedSettingsViewModel(selection);

        Assert.True(viewModel.IsClassicSelected);
        Assert.False(viewModel.IsEnhancedSelected);
        Assert.False(viewModel.IsEnhancedUnlocked);
        Assert.Contains("Kestrel-IX", viewModel.EnhancedLockHint, StringComparison.Ordinal);
        Assert.False(viewModel.CanSelectEnhanced);
        Assert.False(viewModel.SelectEnhancedCommand.CanExecute(null));

        game.Publish(FakeGame.CreateView(hardware: UnlockedHardware));

        Assert.True(viewModel.IsEnhancedUnlocked);
        Assert.Equal(string.Empty, viewModel.EnhancedLockHint);
        Assert.True(viewModel.CanSelectEnhanced);
        Assert.True(viewModel.SelectEnhancedCommand.CanExecute(null));

        await viewModel.SelectEnhancedCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsEnhancedSelected);
        Assert.Equal(InterfaceKind.Enhanced, selection.EffectiveInterface);
        Assert.Equal(InterfaceKinds.Enhanced, settings.Load().Interface);
        Assert.False(viewModel.SelectEnhancedCommand.CanExecute(null));
        Assert.True(viewModel.SelectClassicCommand.CanExecute(null));

        await viewModel.SelectClassicCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsClassicSelected);
        Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
        Assert.Equal(InterfaceKinds.Classic, settings.Load().Interface);
    }

    [Fact]
    public async Task Selector_WhenSelectionRejected_ShowsStatusAndRecovers()
    {
        var selection = new StubInterfaceSelection
        {
            IsEnhancedUnlocked = true
        };
        selection.SelectHandler = _ => Task.FromResult(
            InterfaceSelectionResult.Rejected("Unable to save interface preference."));
        using var viewModel = new EnhancedSettingsViewModel(selection);
        Assert.True(viewModel.SelectEnhancedCommand.CanExecute(null));

        await viewModel.SelectEnhancedCommand.ExecuteAsync(null);

        Assert.Equal("Unable to save interface preference.", viewModel.Status);
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.SelectEnhancedCommand.CanExecute(null));
        Assert.Single(selection.Requests);
        Assert.Equal(InterfaceKind.Enhanced, selection.Requests[0]);
    }

    [Fact]
    public async Task Selector_WhileSelectionInFlight_DisablesBothOptions()
    {
        var selection = new StubInterfaceSelection
        {
            IsEnhancedUnlocked = true
        };
        var pending = new TaskCompletionSource<InterfaceSelectionResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        selection.SelectHandler = _ => pending.Task;
        using var viewModel = new EnhancedSettingsViewModel(selection);

        var changedProperties = new List<string>();
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is not null)
                changedProperties.Add(args.PropertyName);
        };

        var command = viewModel.SelectEnhancedCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsBusy);
        Assert.False(viewModel.SelectClassicCommand.CanExecute(null));
        Assert.False(viewModel.SelectEnhancedCommand.CanExecute(null));
        Assert.Contains(nameof(EnhancedSettingsViewModel.IsClassicOptionEnabled), changedProperties);
        Assert.Contains(nameof(EnhancedSettingsViewModel.IsEnhancedOptionEnabled), changedProperties);

        selection.EffectiveInterface = InterfaceKind.Enhanced;
        pending.SetResult(InterfaceSelectionResult.Success());
        await command;

        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.IsEnhancedSelected);
        Assert.False(viewModel.SelectEnhancedCommand.CanExecute(null));
        Assert.True(viewModel.SelectClassicCommand.CanExecute(null));
    }

    private sealed class StubInterfaceSelection : IInterfaceSelection
    {
        public InterfaceKind EffectiveInterface { get; set; } = InterfaceKind.Classic;

        public InterfaceKind StoredPreference => EffectiveInterface;

        public bool IsEnhancedUnlocked { get; set; }

        public event Action? Changed;

        public List<InterfaceKind> Requests { get; } = [];

        public Func<InterfaceKind, Task<InterfaceSelectionResult>> SelectHandler { get; set; } =
            _ => Task.FromResult(InterfaceSelectionResult.Success());

        public IReadOnlyList<InterfaceOption> GetOptions() =>
        [
            new InterfaceOption(InterfaceKind.Classic, "Classic", true, EffectiveInterface == InterfaceKind.Classic),
            new InterfaceOption(InterfaceKind.Enhanced, "Enhanced", IsEnhancedUnlocked, EffectiveInterface == InterfaceKind.Enhanced)
        ];

        public Task<InterfaceSelectionResult> SelectAsync(
            InterfaceKind kind,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(kind);
            return SelectHandler(kind);
        }

        public void RaiseChanged() => Changed?.Invoke();
    }
}
