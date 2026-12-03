using Microsoft.Extensions.DependencyInjection;

namespace NullByte.Navigation;

public sealed class NavigationService(IServiceProvider serviceProvider) : INavigationService
{
    private object? _currentViewModel;

    public object? CurrentViewModel => _currentViewModel;
    public event EventHandler? CurrentViewModelChanged;

    public void NavigateTo<TViewModel>() where TViewModel : class
    {
        var viewModel = serviceProvider.GetRequiredService<TViewModel>();
        if (ReferenceEquals(_currentViewModel, viewModel)) return;
        _currentViewModel = viewModel;
        CurrentViewModelChanged?.Invoke(this, EventArgs.Empty);
    }
}
