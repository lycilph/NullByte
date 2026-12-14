using Microsoft.Extensions.DependencyInjection;

namespace NullByte.Presentation.Navigation;

public sealed class NavigationService(IServiceProvider serviceProvider) : INavigationService
{
    public object? CurrentViewModel { get; private set; }
    public event EventHandler? CurrentViewModelChanged;

    public void NavigateTo<TViewModel>() where TViewModel : class =>
        NavigateTo(serviceProvider.GetRequiredService<TViewModel>());

    public void NavigateTo(object viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (ReferenceEquals(CurrentViewModel, viewModel))
            return;

        CurrentViewModel = viewModel;
        CurrentViewModelChanged?.Invoke(this, EventArgs.Empty);
    }
}
