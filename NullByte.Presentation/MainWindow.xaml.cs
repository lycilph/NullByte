using NullByte.Presentation.ViewModels;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Input;

namespace NullByte.Presentation;

public partial class MainWindow : Window
{
    private bool isStartupActive = true;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        PreviewKeyDown += OnStartupPreviewKeyDown;
        PreviewMouseDown += OnStartupPreviewMouseDown;
        Startup.RevealRequested += OnStartupRevealRequested;
        Startup.Dismissed += OnStartupDismissed;
    }

    public event EventHandler? RevealRequested;

    public void ShowShell()
    {
        ShellContent.Visibility = Visibility.Visible;
        ShellContent.IsHitTestVisible = true;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is MainWindowViewModel oldViewModel)
            oldViewModel.Lines.CollectionChanged -= OnLinesChanged;
        if (e.NewValue is MainWindowViewModel newViewModel)
            newViewModel.Lines.CollectionChanged += OnLinesChanged;
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
            OutputScroll.ScrollToEnd();
    }

    private void OnStartupPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!isStartupActive)
            return;

        if (e.Key == Key.System && e.SystemKey == Key.F4)
            return;

        e.Handled = true;
        Startup.Skip();
    }

    private void OnStartupPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!isStartupActive)
            return;

        e.Handled = true;
        Startup.Skip();
    }

    private void OnStartupRevealRequested(object? sender, EventArgs e)
    {
        RevealRequested?.Invoke(this, EventArgs.Empty);
        ShowShell();
    }

    private void OnStartupDismissed(object? sender, EventArgs e)
    {
        isStartupActive = false;
        PreviewKeyDown -= OnStartupPreviewKeyDown;
        PreviewMouseDown -= OnStartupPreviewMouseDown;
        InputBox.Focus();
    }

    private void OnReplayStartupClick(object sender, RoutedEventArgs e)
    {
        if (isStartupActive)
            return;

        isStartupActive = true;
        PreviewKeyDown += OnStartupPreviewKeyDown;
        PreviewMouseDown += OnStartupPreviewMouseDown;
        Startup.Restart();
    }
}
