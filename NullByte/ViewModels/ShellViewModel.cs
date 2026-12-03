using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Navigation;

namespace NullByte.ViewModels;

public partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private object? _current;

    public ShellViewModel(INavigationService navigation)
    {
        _navigation = navigation;
        _navigation.CurrentViewModelChanged += OnCurrentViewModelChanged;
        _navigation.NavigateTo<MainViewModel>();
    }

    private void OnCurrentViewModelChanged(object? sender, EventArgs e)
    {
        Current = _navigation.CurrentViewModel;
    }
}
