using MahApps.Metro.Controls;
using NullByte.Presentation.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace NullByte.Presentation;

public partial class ShellWindow : MetroWindow
{
    private static readonly Uri ClassicThemeUri = new("/NullByte;component/Resources/ClassicTheme.xaml", UriKind.Relative);
    private static readonly Uri EnhancedThemeUri = new("/NullByte;component/Resources/EnhancedTheme.xaml", UriKind.Relative);

    private MainWindowViewModel? viewModel;
    private ResourceDictionary? activeTheme;

    public ShellWindow()
    {
        InitializeComponent();
        UpdateActiveTheme();
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Activated += OnActivated;
        PreviewKeyDown += OnStartupPreviewKeyDown;
        StartupOverlay.PreviewMouseDown += OnStartupPreviewMouseDown;
        DebugPanel.Dismissed += OnDebugPanelDismissed;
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
        UpdateActiveTheme();
    }

    private void DetachViewModel(MainWindowViewModel? oldViewModel)
    {
        if (oldViewModel is null)
            return;

        oldViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        oldViewModel.Startup.Dismissed -= OnStartupDismissed;
        viewModel = null;
        UpdateActiveTheme();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(MainWindowViewModel.ActiveInterface) or nameof(MainWindowViewModel.Enhanced)))
            return;

        UpdateActiveTheme();
        if (viewModel?.Startup.IsShellVisible == true)
            FocusActiveShell();
    }

    private void OnDebugPanelDismissed(object? sender, EventArgs e)
    {
        if (viewModel?.Startup is { IsShellVisible: true, IsOverlayVisible: false })
            FocusActiveShell();
    }

    private void UpdateActiveTheme()
    {
        var source = viewModel?.IsEnhancedShell == true ? EnhancedThemeUri : ClassicThemeUri;
        if (activeTheme?.Source == source)
            return;

        var next = new ResourceDictionary { Source = source };
        if (activeTheme is null)
            Resources.MergedDictionaries.Add(next);
        else
            Resources.MergedDictionaries[Resources.MergedDictionaries.IndexOf(activeTheme)] = next;
        activeTheme = next;

        if (WindowButtonCommands is not null)
            WindowButtonCommands.Foreground = OverrideDefaultWindowCommandsBrush;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => FocusActiveShellWhenOverlayHidden();

    private void OnActivated(object? sender, EventArgs e) => FocusActiveShellWhenOverlayHidden();

    private void FocusActiveShellWhenOverlayHidden()
    {
        if (viewModel?.Startup.IsOverlayVisible != true)
            FocusActiveShell();
    }

    private void FocusActiveShell()
    {
        if (viewModel?.Debug?.IsPanelVisible == true)
        {
            DebugPanel.FocusPanel();
            return;
        }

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
