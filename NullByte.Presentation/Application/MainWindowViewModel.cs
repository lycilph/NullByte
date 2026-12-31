using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.Application.Composition;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Application.Theme;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Startup;
using System.ComponentModel;

namespace NullByte.Presentation.Application;

/// <summary>
/// Host shell view model. It selects the active interface root and owns only
/// shell-level startup/debug behavior; interface composition lives elsewhere.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly Dictionary<InterfaceKind, IInterfacePresentation> interfaces = [];
    private IInterfaceSelection? interfaceSelection;

    public MainWindowViewModel(StartupViewModel startup)
    {
        ArgumentNullException.ThrowIfNull(startup);
        Startup = startup;
        Startup.PropertyChanged += OnStartupPropertyChanged;
    }

    public StartupViewModel Startup { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleDebugPanelCommand))]
    public partial DebugViewModel? Debug { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsClassicShell))]
    [NotifyPropertyChangedFor(nameof(IsEnhancedShell))]
    [NotifyPropertyChangedFor(nameof(ActiveRoot))]
    public partial InterfaceKind ActiveInterface { get; set; } = InterfaceKind.Classic;

    [ObservableProperty]
    public partial AppTheme ActiveTheme { get; set; } = AppTheme.Dark;

    public object? ClassicRoot => RootFor(InterfaceKind.Classic);

    public object? EnhancedRoot => RootFor(InterfaceKind.Enhanced);

    public object? ActiveRoot => RootFor(ActiveInterface);

    public bool IsClassicShell => ActiveInterface == InterfaceKind.Classic;

    public bool IsEnhancedShell => ActiveInterface == InterfaceKind.Enhanced;

    public void AttachPresentation(
        IInterfaceSelection interfaceSelection,
        DebugViewModel debug,
        IEnumerable<IInterfacePresentation> presentations)
    {
        ArgumentNullException.ThrowIfNull(interfaceSelection);
        ArgumentNullException.ThrowIfNull(debug);
        ArgumentNullException.ThrowIfNull(presentations);

        if (this.interfaceSelection is not null)
            throw new InvalidOperationException("Presentation is already attached.");

        foreach (var presentation in presentations)
        {
            ArgumentNullException.ThrowIfNull(presentation);
            interfaces.Add(presentation.Kind, presentation);
        }

        this.interfaceSelection = interfaceSelection;
        interfaceSelection.Changed += OnInterfaceSelectionChanged;
        Debug = debug;
        ActiveInterface = interfaceSelection.EffectiveInterface;
        OnPropertyChanged(nameof(ClassicRoot));
        OnPropertyChanged(nameof(EnhancedRoot));
        OnPropertyChanged(nameof(ActiveRoot));
    }

    public void Dispose()
    {
        Startup.PropertyChanged -= OnStartupPropertyChanged;
        if (interfaceSelection is not null)
            interfaceSelection.Changed -= OnInterfaceSelectionChanged;
        interfaces.Clear();
    }

    private object? RootFor(InterfaceKind kind) =>
        interfaces.TryGetValue(kind, out var presentation)
            ? presentation.RootViewModel
            : null;

    private bool CanToggleDebugPanel() => Debug is not null && !Startup.IsOverlayVisible;

    [RelayCommand(CanExecute = nameof(CanToggleDebugPanel))]
    private void ToggleDebugPanel()
    {
        if (!CanToggleDebugPanel())
            return;
        Debug!.TogglePanelCommand.Execute(null);
    }

    private void OnStartupPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(StartupViewModel.IsOverlayVisible))
            return;

        if (Startup.IsOverlayVisible && Debug?.IsPanelVisible == true)
            Debug.IsPanelVisible = false;
        ToggleDebugPanelCommand.NotifyCanExecuteChanged();
    }

    private void OnInterfaceSelectionChanged() =>
        ActiveInterface = interfaceSelection?.EffectiveInterface ?? InterfaceKind.Classic;
}
