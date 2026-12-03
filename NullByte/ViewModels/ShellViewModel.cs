using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Navigation;

namespace NullByte.ViewModels;

public partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService navigation;

    [ObservableProperty]
    private object? _current;

    public ShellViewModel(INavigationService navigation)
    {
        this.navigation = navigation;
        this.navigation.CurrentViewModelChanged += OnCurrentViewModelChanged;
        this.navigation.NavigateTo<MainViewModel>();
    }

    private void OnCurrentViewModelChanged(object? sender, EventArgs e)
    {
        Current = navigation.CurrentViewModel;
    }
}
