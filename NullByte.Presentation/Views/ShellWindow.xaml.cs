using NullByte.Presentation.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace NullByte.Presentation;

public partial class ShellWindow : Window
{
    private MainWindowViewModel? viewModel;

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
    }

    private void DetachViewModel(MainWindowViewModel? oldViewModel)
    {
        if (oldViewModel is null)
            return;

        oldViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        oldViewModel.Startup.Dismissed -= OnStartupDismissed;
        viewModel = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(MainWindowViewModel.ActiveInterface) or nameof(MainWindowViewModel.Enhanced)))
            return;
        if (viewModel?.Startup.IsShellVisible == true)
            FocusActiveShell();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (viewModel?.Startup.IsOverlayVisible != true)
            FocusActiveShell();
    }

    private void OnActivated(object? sender, EventArgs e)
    {
        if (viewModel?.Startup.IsOverlayVisible != true)
            FocusActiveShell();
    }

    private void FocusActiveShell()
    {
        if (viewModel?.IsEnhancedShell == true)
            EnhancedShell.FocusActiveSurface();
        else
            ClassicShell.FocusActiveSurface();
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
        FocusActiveShell();
    }
}
