using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Navigation;
using NullByte.ViewModels.Workspace;

namespace NullByte.ViewModels.Shell;

public partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService navigation;

    [ObservableProperty]
    public partial object? Current { get; set; }

    public ShellViewModel(INavigationService navigation)
    {
        this.navigation = navigation;
        this.navigation.CurrentViewModelChanged += OnCurrentViewModelChanged;
        this.navigation.NavigateTo<WorkspaceViewModel>();
    }

    private void OnCurrentViewModelChanged(object? sender, EventArgs e)
    {
        Current = navigation.CurrentViewModel;
    }
}
