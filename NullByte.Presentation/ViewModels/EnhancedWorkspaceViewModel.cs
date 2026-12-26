using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Presentation.Activities;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Projection;
using System.ComponentModel;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

public sealed partial class EnhancedWorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly ViewProjection projection;

    public EnhancedWorkspaceViewModel(
        IGame game,
        TerminalViewModel terminal,
        ActivityPresenter activity,
        IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(dispatcher);

        Terminal = terminal;
        Activity = activity;
        Journal = new EnhancedJournalViewModel(game, dispatcher);
        Operation = new TerminalOperationViewModel(game, dispatcher);
        HasUnseenJournalEntries = Journal.HasUnseenEntries;
        Botnet = new BotnetViewModel(game, dispatcher);
        Cloud = new CloudServersViewModel(game, dispatcher);
        Journal.PropertyChanged += OnJournalPropertyChanged;
        Activity.PropertyChanged += OnActivityPropertyChanged;
        projection = ViewProjection.Bind(
            game,
            dispatcher,
            _ => game.Clock.Elapsed,
            elapsed => ElapsedTimeDisplay = FormatElapsed(elapsed));
    }

    public TerminalViewModel Terminal { get; }

    public ActivityPresenter Activity { get; }

    public EnhancedJournalViewModel Journal { get; }

    public TerminalOperationViewModel Operation { get; }

    public BotnetViewModel Botnet { get; }

    public CloudServersViewModel Cloud { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsJournalTabActive))]
    public partial bool IsTerminalTabActive { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsJournalTabActive))]
    public partial bool IsBotnetTabActive { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsJournalTabActive))]
    public partial bool IsCloudTabActive { get; set; }

    public bool IsJournalTabActive => !IsTerminalTabActive && !IsBotnetTabActive && !IsCloudTabActive;

    public bool CanSwitchTabs => !Activity.IsBlocking;

    [ObservableProperty]
    public partial string ElapsedTimeDisplay { get; set; } = "00:00";

    [ObservableProperty]
    public partial bool HasUnseenJournalEntries { get; set; }

    public void Dispose()
    {
        projection.Dispose();
        Journal.PropertyChanged -= OnJournalPropertyChanged;
        Activity.PropertyChanged -= OnActivityPropertyChanged;
        Journal.Dispose();
        Operation.Dispose();
        Botnet.Dispose();
        Cloud.Dispose();
    }

    [RelayCommand(CanExecute = nameof(CanSwitchTabs))]
    private void ShowTerminalTab()
    {
        CloseBotnetTab();
        IsCloudTabActive = false;
        IsTerminalTabActive = true;
    }

    [RelayCommand(CanExecute = nameof(CanSwitchTabs))]
    private async Task ShowBotnetTabAsync()
    {
        CloseBotnetTab();
        IsCloudTabActive = false;
        IsBotnetTabActive = true;
        IsTerminalTabActive = false;
        await Botnet.ActivateAsync();
    }

    [RelayCommand(CanExecute = nameof(CanSwitchTabs))]
    private async Task ShowJournalTabAsync()
    {
        CloseBotnetTab();
        IsCloudTabActive = false;
        IsTerminalTabActive = false;
        await Journal.MarkSeenAsync();
    }

    [RelayCommand(CanExecute = nameof(CanSwitchTabs))]
    private void ShowCloudTab()
    {
        CloseBotnetTab();
        IsCloudTabActive = true;
        IsTerminalTabActive = false;
    }

    private void CloseBotnetTab()
    {
        Botnet.Deactivate();
        IsBotnetTabActive = false;
    }

    private void OnJournalPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EnhancedJournalViewModel.HasUnseenEntries))
            HasUnseenJournalEntries = Journal.HasUnseenEntries;
    }

    private void OnActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ActivityPresenter.IsBlocking))
            return;
        if (Activity.IsBlocking && !IsTerminalTabActive)
            ShowTerminalTab();
        OnPropertyChanged(nameof(CanSwitchTabs));
        ShowTerminalTabCommand.NotifyCanExecuteChanged();
        ShowJournalTabCommand.NotifyCanExecuteChanged();
        ShowBotnetTabCommand.NotifyCanExecuteChanged();
        ShowCloudTabCommand.NotifyCanExecuteChanged();
    }

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalHours >= 1
            ? elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : elapsed.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
}
