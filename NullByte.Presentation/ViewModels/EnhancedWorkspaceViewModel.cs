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
        HasUnseenJournalEntries = Journal.HasUnseenEntries;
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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsJournalTabActive))]
    public partial bool IsTerminalTabActive { get; set; } = true;

    public bool IsJournalTabActive => !IsTerminalTabActive;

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
    }

    [RelayCommand(CanExecute = nameof(CanSwitchTabs))]
    private void ShowTerminalTab() => IsTerminalTabActive = true;

    [RelayCommand(CanExecute = nameof(CanSwitchTabs))]
    private async Task ShowJournalTabAsync()
    {
        IsTerminalTabActive = false;
        await Journal.MarkSeenAsync();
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
            IsTerminalTabActive = true;
        OnPropertyChanged(nameof(CanSwitchTabs));
        ShowTerminalTabCommand.NotifyCanExecuteChanged();
        ShowJournalTabCommand.NotifyCanExecuteChanged();
    }

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalHours >= 1
            ? elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : elapsed.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
}
