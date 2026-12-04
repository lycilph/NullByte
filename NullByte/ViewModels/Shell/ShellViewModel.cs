using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Navigation;
using NullByte.Services;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Workspace;

namespace NullByte.ViewModels.Shell;

public partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService navigation;
    private StartupViewModel? startupViewModel;

    [ObservableProperty]
    public partial object? Current { get; set; }

    public event EventHandler? StartupCompleted;

    public ShellViewModel(INavigationService navigation, ISettingsStore settingsStore)
    {
        this.navigation = navigation;
        this.navigation.CurrentViewModelChanged += OnCurrentViewModelChanged;

        if (settingsStore.Load().ShowStartupAnimation)
            this.navigation.NavigateTo<StartupViewModel>();
        else
            this.navigation.NavigateTo<WorkspaceViewModel>();
    }

    public void ShowWorkspace() => navigation.NavigateTo<WorkspaceViewModel>();

    private void OnCurrentViewModelChanged(object? sender, EventArgs e)
    {
        if (startupViewModel is not null)
            startupViewModel.PropertyChanged -= OnStartupViewModelPropertyChanged;

        Current = navigation.CurrentViewModel;
        startupViewModel = Current as StartupViewModel;

        if (startupViewModel is not null)
            startupViewModel.PropertyChanged += OnStartupViewModelPropertyChanged;
    }

    private void OnStartupViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(StartupViewModel.IsComplete) || startupViewModel?.IsComplete != true)
            return;

        startupViewModel.PropertyChanged -= OnStartupViewModelPropertyChanged;
        StartupCompleted?.Invoke(this, EventArgs.Empty);
    }
}
