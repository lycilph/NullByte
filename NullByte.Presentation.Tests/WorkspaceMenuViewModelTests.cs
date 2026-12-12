using NullByte.Presentation.Navigation;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class WorkspaceMenuViewModelTests
{
    [Fact]
    public void ShowEditorCommand_RaisesEditorRequested()
    {
        var viewModel = new WorkspaceMenuViewModel(new FakeNavigationService());
        var requestCount = 0;
        viewModel.EditorRequested += () => requestCount++;

        viewModel.ShowEditorCommand.Execute(null);

        Assert.Equal(1, requestCount);
    }

    [Fact]
    public void ShowEditorWorkspaceCommand_RaisesEditorWorkspaceRequested()
    {
        var viewModel = new WorkspaceMenuViewModel(new FakeNavigationService());
        var requestCount = 0;
        viewModel.EditorWorkspaceRequested += () => requestCount++;

        viewModel.ShowEditorWorkspaceCommand.Execute(null);

        Assert.Equal(1, requestCount);
    }

    [Fact]
    public void ShowBotnetCommand_RaisesBotnetRequested()
    {
        var viewModel = new WorkspaceMenuViewModel(new FakeNavigationService());
        var requestCount = 0;
        viewModel.BotnetRequested += () => requestCount++;

        viewModel.ShowBotnetCommand.Execute(null);

        Assert.Equal(1, requestCount);
    }

    [Fact]
    public void ShowCloudServersCommand_RaisesCloudServersRequested()
    {
        var viewModel = new WorkspaceMenuViewModel(new FakeNavigationService());
        var requestCount = 0;
        viewModel.CloudServersRequested += () => requestCount++;

        viewModel.ShowCloudServersCommand.Execute(null);

        Assert.Equal(1, requestCount);
    }

    [Fact]
    public void ShowFactionsCommand_RaisesFactionsRequested()
    {
        var viewModel = new WorkspaceMenuViewModel(new FakeNavigationService());
        var count = 0;
        viewModel.FactionsRequested += () => count++;
        viewModel.ShowFactionsCommand.Execute(null);
        Assert.Equal(1, count);
    }

    [Fact]
    public void ShowActivityCommands_RaiseTheRequestedActivityArea()
    {
        var viewModel = new WorkspaceMenuViewModel(new FakeNavigationService());
        var requested = new List<string>();
        viewModel.ActivityRequested += requested.Add;

        viewModel.ShowWorkCommand.Execute(null);
        viewModel.ShowStudyCommand.Execute(null);
        viewModel.ShowTrainingCommand.Execute(null);
        viewModel.ShowCrimeCommand.Execute(null);

        Assert.Equal(["Work", "Study", "Training", "Crime"], requested);
    }

    private sealed class FakeNavigationService : INavigationService
    {
        public object? CurrentViewModel { get; private set; }

        public event EventHandler? CurrentViewModelChanged;

        public void NavigateTo<TViewModel>() where TViewModel : class
        {
            CurrentViewModel = typeof(TViewModel);
            CurrentViewModelChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
