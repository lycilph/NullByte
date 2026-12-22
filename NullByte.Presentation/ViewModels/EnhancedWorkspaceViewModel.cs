using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Presentation.Activities;
using NullByte.Presentation.Infrastructure;
using System.ComponentModel;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

public sealed partial class EnhancedWorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly IDispatcher dispatcher;
    private readonly IDisposable subscription;
    private int disposed;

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

        this.game = game;
        this.dispatcher = dispatcher;
        Terminal = terminal;
        Activity = activity;
        Journal = new EnhancedJournalViewModel(game, dispatcher);
        HasUnseenJournalEntries = Journal.HasUnseenEntries;
        Journal.PropertyChanged += OnJournalPropertyChanged;
        Activity.PropertyChanged += OnActivityPropertyChanged;
        subscription = game.Views.Subscribe(_ => dispatcher.Post(UpdateElapsed));
        UpdateElapsed();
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
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        subscription.Dispose();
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

    private void UpdateElapsed()
    {
        if (Volatile.Read(ref disposed) != 0)
            return;
        ElapsedTimeDisplay = FormatElapsed(game.Clock.Elapsed);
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
