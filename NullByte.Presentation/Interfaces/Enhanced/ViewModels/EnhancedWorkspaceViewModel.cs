using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using System.ComponentModel;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Shared.ViewModels;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels;

public sealed partial class EnhancedWorkspaceViewModel : ObservableObject, IDisposable
{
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
        Journal.PropertyChanged += OnJournalPropertyChanged;
        Activity.PropertyChanged += OnActivityPropertyChanged;
    }

    public TerminalViewModel Terminal { get; }

    public ActivityPresenter Activity { get; }

    public EnhancedJournalViewModel Journal { get; }

    public TerminalOperationViewModel Operation { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsJournalTabActive))]
    public partial bool IsTerminalTabActive { get; set; } = true;

    public bool IsJournalTabActive => !IsTerminalTabActive;

    public bool CanSwitchTabs => !Activity.IsBlocking;

    [ObservableProperty]
    public partial bool HasUnseenJournalEntries { get; set; }

    public void Dispose()
    {
        Journal.PropertyChanged -= OnJournalPropertyChanged;
        Activity.PropertyChanged -= OnActivityPropertyChanged;
        Journal.Dispose();
        Operation.Dispose();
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
            ShowTerminalTab();
        OnPropertyChanged(nameof(CanSwitchTabs));
        ShowTerminalTabCommand.NotifyCanExecuteChanged();
        ShowJournalTabCommand.NotifyCanExecuteChanged();
    }
}
