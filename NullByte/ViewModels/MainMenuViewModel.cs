using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Navigation;

namespace NullByte.ViewModels;

public partial class MainMenuViewModel : ObservableObject
{
    private readonly INavigationService _navigation;

    public MainMenuViewModel(INavigationService navigation) => _navigation = navigation;

    [RelayCommand]
    private void ShowWorkspace() => _navigation.NavigateTo<MainViewModel>();
}
