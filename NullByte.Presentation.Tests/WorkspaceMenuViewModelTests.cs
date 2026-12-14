using NullByte.Presentation.Navigation;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.ViewModels.Editor;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class WorkspaceMenuViewModelTests
{
    [Fact]
    public void ShowEditorCommand_NavigatesToEditorWorkspace()
    {
        var navigation = new FakeNavigationService();
        var viewModel = new WorkspaceMenuViewModel(navigation);

        viewModel.ShowEditorCommand.Execute(null);

        Assert.Contains(typeof(EditorWorkspaceViewModel), navigation.NavigatedTo);
    }

    [Fact]
    public void ShowSystemCommand_RaisesSystemRequested()
    {
        var viewModel = new WorkspaceMenuViewModel(new FakeNavigationService());
        var requestCount = 0;
        viewModel.SystemRequested += () => requestCount++;

        viewModel.ShowSystemCommand.Execute(null);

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

}
