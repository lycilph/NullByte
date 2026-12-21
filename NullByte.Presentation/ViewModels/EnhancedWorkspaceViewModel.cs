using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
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
        FocusedActivityViewModel focusedActivity,
        IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(focusedActivity);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        this.dispatcher = dispatcher;
        Terminal = terminal;
        FocusedActivity = focusedActivity;
        Journal = new EnhancedJournalViewModel(game, dispatcher);
        HasUnseenJournalEntries = Journal.HasUnseenEntries;
        Journal.PropertyChanged += OnJournalPropertyChanged;
        FocusedActivity.PropertyChanged += OnFocusedActivityPropertyChanged;
        subscription = game.Views.Subscribe(_ => dispatcher.Post(UpdateElapsed));
        UpdateElapsed();
    }

    public TerminalViewModel Terminal { get; }

    public FocusedActivityViewModel FocusedActivity { get; }

    public EnhancedJournalViewModel Journal { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsJournalTabActive))]
    public partial bool IsTerminalTabActive { get; set; } = true;

    public bool IsJournalTabActive => !IsTerminalTabActive;

    public bool CanSwitchTabs => !FocusedActivity.IsBlocking;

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
        FocusedActivity.PropertyChanged -= OnFocusedActivityPropertyChanged;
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

    private void OnFocusedActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(FocusedActivityViewModel.IsBlocking))
            return;
        if (FocusedActivity.IsBlocking && !IsTerminalTabActive)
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
