using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Navigation;

namespace NullByte.ViewModels;

public partial class MainMenuViewModel : ObservableObject
{
    private readonly INavigationService navigation;

    public MainMenuViewModel(INavigationService navigation) => this.navigation = navigation;

    [RelayCommand]
    private void ShowWorkspace() => navigation.NavigateTo<MainViewModel>();

    [RelayCommand]
    private void ShowSettings() => navigation.NavigateTo<SettingsViewModel>();
}
