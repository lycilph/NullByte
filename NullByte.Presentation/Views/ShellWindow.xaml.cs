using NullByte.Presentation.ViewModels;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace NullByte.Presentation;

public partial class ShellWindow : Window
{
    private MainWindowViewModel? viewModel;
    private TerminalViewModel? terminal;
    private FocusedActivityViewModel? focusedActivity;

    public ShellWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Activated += OnActivated;
        PreviewKeyDown += OnStartupPreviewKeyDown;
        PreviewMouseDown += OnStartupPreviewMouseDown;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        DetachViewModel(e.OldValue as MainWindowViewModel);
        AttachViewModel(e.NewValue as MainWindowViewModel);
    }

    private void AttachViewModel(MainWindowViewModel? newViewModel)
    {
        if (newViewModel is null)
            return;

        viewModel = newViewModel;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.Startup.Dismissed += OnStartupDismissed;
        HookTerminal(newViewModel.Terminal);
        HookFocusedActivity(newViewModel.FocusedActivity);
    }

    private void DetachViewModel(MainWindowViewModel? oldViewModel)
    {
        if (oldViewModel is null)
            return;

        oldViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        oldViewModel.Startup.Dismissed -= OnStartupDismissed;
        UnhookTerminal();
        UnhookFocusedActivity();
        viewModel = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.Terminal))
        {
            UnhookTerminal();
            HookTerminal(viewModel?.Terminal);
            if (viewModel?.Startup.IsShellVisible == true)
                FocusActiveSurface();
            return;
        }

        if (e.PropertyName == nameof(MainWindowViewModel.FocusedActivity))
        {
            UnhookFocusedActivity();
            HookFocusedActivity(viewModel?.FocusedActivity);
            if (viewModel?.Startup.IsShellVisible == true)
                FocusActiveSurface();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (viewModel?.Startup.IsOverlayVisible != true)
            FocusActiveSurface();
    }

    private void OnActivated(object? sender, EventArgs e)
    {
        if (viewModel?.Startup.IsOverlayVisible != true)
            FocusActiveSurface();
    }

    private void HookTerminal(TerminalViewModel? newTerminal)
    {
        if (newTerminal is null)
            return;

        terminal = newTerminal;
        terminal.Lines.CollectionChanged += OnLinesChanged;
        terminal.PropertyChanged += OnTerminalPropertyChanged;
    }

    private void UnhookTerminal()
    {
        if (terminal is null)
            return;

        terminal.Lines.CollectionChanged -= OnLinesChanged;
        terminal.PropertyChanged -= OnTerminalPropertyChanged;
        terminal = null;
    }

    private void HookFocusedActivity(FocusedActivityViewModel? newFocusedActivity)
    {
        if (newFocusedActivity is null)
            return;

        focusedActivity = newFocusedActivity;
        focusedActivity.PropertyChanged += OnFocusedActivityPropertyChanged;
    }

    private void UnhookFocusedActivity()
    {
        if (focusedActivity is null)
            return;

        focusedActivity.PropertyChanged -= OnFocusedActivityPropertyChanged;
        focusedActivity = null;
    }

    private void OnFocusedActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FocusedActivityViewModel.IsBlocking))
            FocusActiveSurface();
    }

    private void FocusActiveSurface()
    {
        if (focusedActivity?.IsBlocking == true)
            FocusFocusedPanel();
        else
            FocusInputAtEnd();
    }

    private void OnTerminalPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TerminalViewModel.HighlightedCandidate))
        {
            if (terminal?.IsCompletionOpen == true && terminal.HighlightedCandidate is { } candidate)
                ScrollCandidateIntoView(candidate);
            return;
        }

        if (e.PropertyName == nameof(TerminalViewModel.IsCompletionOpen) &&
            terminal?.IsCompletionOpen == true &&
            terminal.HighlightedCandidate is { } highlighted)
        {
            ScrollCandidateIntoView(highlighted);
            return;
        }

        if (e.PropertyName != nameof(TerminalViewModel.IsInputEnabled) || terminal?.IsInputEnabled != true)
            return;

        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (InputBox.IsEnabled && IsActive)
                InputBox.Focus();
        }));
    }

    private void ScrollCandidateIntoView(string candidate)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (terminal?.IsCompletionOpen == true)
                CompletionList.ScrollIntoView(candidate);
        }));
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
            OutputScroll.ScrollToEnd();
    }

    private async void OnInputPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (terminal is null || terminal.IsBlocked)
            return;

        if (e.Key == Key.Tab)
        {
            e.Handled = true;
            if (terminal.IsCompletionOpen)
            {
                terminal.MoveCompletionHighlight(1);
                return;
            }

            if (InputBox.CaretIndex != InputBox.Text.Length)
            {
                InputBox.CaretIndex = InputBox.Text.Length;
                return;
            }

            var handled = await terminal.CompleteAsync();
            if (handled)
                FocusInputAtEnd();
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (terminal.IsCompletionOpen)
            {
                terminal.CloseCompletion();
                return;
            }

            terminal.ClearInput();
            FocusInputAtEnd();
            return;
        }

        if (!terminal.IsCompletionOpen)
        {
            if (e.Key == Key.Up)
            {
                terminal.MoveHistory(-1);
                e.Handled = true;
                FocusInputAtEnd();
            }
            else if (e.Key == Key.Down)
            {
                terminal.MoveHistory(1);
                e.Handled = true;
                FocusInputAtEnd();
            }

            return;
        }

        switch (e.Key)
        {
            case Key.Up:
                terminal.MoveCompletionHighlight(-1);
                e.Handled = true;
                break;
            case Key.Down:
                terminal.MoveCompletionHighlight(1);
                e.Handled = true;
                break;
            case Key.Enter:
                terminal.AcceptHighlightedCompletion();
                e.Handled = true;
                FocusInputAtEnd();
                break;
            case Key.Back:
            case Key.Delete:
            case Key.Space:
                terminal.CloseCompletion();
                break;
        }
    }

    private void OnInputPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (terminal is null || terminal.IsBlocked)
            return;
        if (terminal.IsCompletionOpen)
            terminal.CloseCompletion();
    }

    private void OnInputSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (terminal is null || terminal.IsBlocked)
            return;
        terminal.InvalidatePendingCompletion();
    }

    private void OnCompletionListMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (terminal is null || terminal.IsBlocked || e.OriginalSource is not DependencyObject source)
            return;

        if (ItemsControl.ContainerFromElement(CompletionList, source) is not ListBoxItem item)
            return;

        if ((item.Content as string ?? item.DataContext as string) is not { } candidate)
            return;

        terminal.AcceptCompletion(candidate);
        e.Handled = true;
        FocusInputAtEnd();
    }

    private void FocusInputAtEnd()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!InputBox.IsEnabled || !InputBox.IsVisible)
                return;

            InputBox.Focus();
            Keyboard.Focus(InputBox);
            InputBox.CaretIndex = InputBox.Text.Length;
            InputBox.SelectionLength = 0;
        }));
    }

    private void FocusFocusedPanel()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!FocusedActivityPanel.IsVisible)
                return;

            if (BackgroundButton.IsEnabled && BackgroundButton.IsVisible)
            {
                BackgroundButton.Focus();
                Keyboard.Focus(BackgroundButton);
            }
            else if (StopButton.IsEnabled && StopButton.IsVisible)
            {
                StopButton.Focus();
                Keyboard.Focus(StopButton);
            }
        }));
    }

    private void OnStartupPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (viewModel is null || !viewModel.Startup.IsOverlayVisible)
            return;

        if (e.Key == Key.System && e.SystemKey == Key.F4)
            return;

        e.Handled = true;
        viewModel.Startup.SkipCommand.Execute(null);
    }

    private void OnStartupPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (viewModel is null || !viewModel.Startup.IsOverlayVisible)
            return;

        e.Handled = true;
        viewModel.Startup.SkipCommand.Execute(null);
    }

    private void OnStartupDismissed(object? sender, EventArgs e)
    {
        FocusActiveSurface();
    }
}
