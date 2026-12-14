using NullByte.Presentation.Navigation;

namespace NullByte.Presentation.Tests.Infrastructure;

/// <summary>Navigation fake recording navigated view-model types.</summary>
internal sealed class FakeNavigationService : INavigationService
{
    public List<Type> NavigatedTo { get; } = [];

    public object? NextViewModel { get; set; }

    public object? CurrentViewModel { get; private set; }

    public event EventHandler? CurrentViewModelChanged;

    public void NavigateTo<TViewModel>() where TViewModel : class
    {
        NavigatedTo.Add(typeof(TViewModel));
        CurrentViewModel = NextViewModel ?? typeof(TViewModel);
        CurrentViewModelChanged?.Invoke(this, EventArgs.Empty);
    }

    public void NavigateTo(object viewModel)
    {
        CurrentViewModel = viewModel;
        CurrentViewModelChanged?.Invoke(this, EventArgs.Empty);
    }
}
