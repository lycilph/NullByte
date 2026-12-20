using NullByte.Presentation.ViewModels;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace NullByte.Presentation;

public partial class ShellWindow : Window
{
    private MainWindowViewModel? viewModel;
    private TerminalViewModel? terminal;

    public ShellWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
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
    }

    private void DetachViewModel(MainWindowViewModel? oldViewModel)
    {
        if (oldViewModel is null)
            return;

        oldViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        oldViewModel.Startup.Dismissed -= OnStartupDismissed;
        UnhookTerminal();
        viewModel = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainWindowViewModel.Terminal))
            return;

        UnhookTerminal();
        HookTerminal(viewModel?.Terminal);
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

    private void OnTerminalPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TerminalViewModel.IsInputEnabled) || terminal?.IsInputEnabled != true)
            return;

        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (InputBox.IsEnabled && IsActive)
                InputBox.Focus();
        }));
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
            OutputScroll.ScrollToEnd();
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
        InputBox.Focus();
    }
}
