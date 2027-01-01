using ControlzEx.Theming;
using MahApps.Metro.Controls;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NullByte.Presentation.Application.Theme;
using NullByte.Presentation.Shared.Controls;

namespace NullByte.Presentation.Application;

public partial class ShellWindow : MetroWindow
{
    private static readonly Uri ClassicThemeUri = new("/NullByte;component/Interfaces/Classic/Resources/ClassicTheme.xaml", UriKind.Relative);
    private static readonly Uri ClassicLightThemeUri = new("/NullByte;component/Interfaces/Classic/Resources/ClassicLightTheme.xaml", UriKind.Relative);
    private static readonly Uri EnhancedThemeUri = new("/NullByte;component/Interfaces/Enhanced/Resources/EnhancedTheme.xaml", UriKind.Relative);
    private static readonly Uri EnhancedLightThemeUri = new("/NullByte;component/Interfaces/Enhanced/Resources/EnhancedLightTheme.xaml", UriKind.Relative);
    private static readonly Uri ClassicIconUri = new("pack://application:,,,/NullByte;component/Interfaces/Classic/Resources/nullbyte.classic.ico", UriKind.Absolute);
    private static readonly Uri EnhancedIconUri = new("pack://application:,,,/NullByte;component/Interfaces/Enhanced/Resources/nullbyte.enhanced.ico", UriKind.Absolute);

    private MainWindowViewModel? viewModel;
    private ResourceDictionary? activeTheme;
    private string? appliedMahAppsTheme;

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
        ContentEditorOverlay.Dismissed += OnContentEditorDismissed;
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
        if (e.PropertyName is not (nameof(MainWindowViewModel.ActiveInterface) or nameof(MainWindowViewModel.ActiveRoot) or nameof(MainWindowViewModel.ActiveTheme)))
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

    private void OnContentEditorDismissed(object? sender, EventArgs e)
    {
        if (viewModel?.Startup is { IsShellVisible: true, IsOverlayVisible: false })
            FocusActiveShell();
    }

    private void UpdateActiveTheme()
    {
        var isEnhanced = viewModel?.IsEnhancedShell == true;
        var isLight = viewModel?.ActiveTheme == AppTheme.Light;
        var source = (isEnhanced, isLight) switch
        {
            (true, true) => EnhancedLightThemeUri,
            (true, false) => EnhancedThemeUri,
            (false, true) => ClassicLightThemeUri,
            (false, false) => ClassicThemeUri
        };
        if (activeTheme?.Source == source)
            return;

        var next = new ResourceDictionary { Source = source };
        if (activeTheme is null)
            Resources.MergedDictionaries.Add(next);
        else
            Resources.MergedDictionaries[Resources.MergedDictionaries.IndexOf(activeTheme)] = next;
        activeTheme = next;
        Icon = new BitmapImage(isEnhanced ? EnhancedIconUri : ClassicIconUri);

        var mahAppsTheme = isLight ? "Light.Green" : "Dark.Green";
        if (System.Windows.Application.Current is { } application && appliedMahAppsTheme != mahAppsTheme)
        {
            ThemeManager.Current.ChangeTheme(application, mahAppsTheme);
            appliedMahAppsTheme = mahAppsTheme;
        }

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
        if (viewModel?.ContentEditor?.IsOpen == true)
        {
            if (ContentEditorOverlay.Visibility == Visibility.Visible)
                ContentEditorOverlay.FocusEditor();
            return;
        }

        if (viewModel?.Debug?.IsPanelVisible == true)
        {
            DebugPanel.FocusPanel();
            return;
        }

        var shellContent = viewModel?.IsEnhancedShell == true
            ? EnhancedShellContent
            : ClassicShellContent;
        shellContent.ApplyTemplate();
        shellContent.UpdateLayout();
        FindFocusableShell(shellContent)?.FocusActiveSurface();
    }

    private static IFocusableShell? FindFocusableShell(DependencyObject root)
    {
        if (root is IFocusableShell shell)
            return shell;

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            if (VisualTreeHelper.GetChild(root, index) is { } child &&
                FindFocusableShell(child) is { } found)
            {
                return found;
            }
        }

        foreach (var child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is DependencyObject dependency &&
                FindFocusableShell(dependency) is { } found)
            {
                return found;
            }
        }

        return null;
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
