using NullByte.Navigation;
using NullByte.Services;
using NullByte.ViewModels.Shell;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class ShellViewModelTests
{
    [Fact]
    public async Task Constructor_WhenStartupAnimationEnabled_ShowsStartupBeforeWorkspace()
    {
        var startupViewModel = new StartupViewModel();
        var navigation = new FakeNavigationService(startupViewModel);
        var shell = new ShellViewModel(navigation, new FakeSettingsStore(showStartupAnimation: true));
        var startupCompletedCount = 0;
        shell.StartupCompleted += (_, _) => startupCompletedCount++;

        Assert.Same(startupViewModel, shell.Current);
        Assert.Equal(new[] { typeof(StartupViewModel) }, navigation.NavigatedViewModels);

        await startupViewModel.RunAsync(_ => Task.CompletedTask);

        Assert.Equal(1, startupCompletedCount);
        Assert.Equal(new[] { typeof(StartupViewModel) }, navigation.NavigatedViewModels);

        shell.ShowWorkspace();

        Assert.Equal(
            new[] { typeof(StartupViewModel), typeof(WorkspaceViewModel) },
            navigation.NavigatedViewModels);
    }

    [Fact]
    public async Task NavigatingToStartupAfterConstruction_RaisesStartupCompleted()
    {
        var startupViewModel = new StartupViewModel();
        var navigation = new FakeNavigationService(startupViewModel);
        var shell = new ShellViewModel(navigation, new FakeSettingsStore(showStartupAnimation: false));
        var startupCompletedCount = 0;
        shell.StartupCompleted += (_, _) => startupCompletedCount++;

        navigation.NavigateTo<StartupViewModel>();
        await startupViewModel.RunAsync(_ => Task.CompletedTask);

        Assert.Same(startupViewModel, shell.Current);
        Assert.Equal(1, startupCompletedCount);
    }

    [Fact]
    public void Constructor_WhenStartupAnimationDisabled_ShowsWorkspaceImmediately()
    {
        var navigation = new FakeNavigationService(new StartupViewModel());

        var shell = new ShellViewModel(navigation, new FakeSettingsStore(showStartupAnimation: false));

        Assert.IsNotType<StartupViewModel>(shell.Current);
        Assert.Equal(new[] { typeof(WorkspaceViewModel) }, navigation.NavigatedViewModels);
    }

    private sealed class FakeNavigationService(StartupViewModel startupViewModel) : INavigationService
    {
        public object? CurrentViewModel { get; private set; }
        public List<Type> NavigatedViewModels { get; } = [];
        public event EventHandler? CurrentViewModelChanged;

        public void NavigateTo<TViewModel>() where TViewModel : class
        {
            NavigatedViewModels.Add(typeof(TViewModel));
            CurrentViewModel = typeof(TViewModel) == typeof(StartupViewModel)
                ? startupViewModel
                : new object();
            CurrentViewModelChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class FakeSettingsStore(bool showStartupAnimation) : ISettingsStore
    {
        public AppSettings Load() => new() { ShowStartupAnimation = showStartupAnimation };
        public void Save(AppSettings settings) { }
    }
}
