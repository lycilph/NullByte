using NullByte.Content.Network;
using NullByte.ContentEditor.Services.Content;
using NullByte.ContentEditor.ViewModels.Drawer;
using NullByte.ContentEditor.ViewModels.Workspace;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Tests.ViewModels.Drawer;

public sealed class DrawerViewModelTests
{
    private static DrawerViewModel CreateViewModel() => new(new WorkspaceViewModel());

    [Fact]
    public void ToggleDrawerCommand_ExpandedDrawer_CollapsesDrawer()
    {
        var viewModel = CreateViewModel();
        viewModel.ToggleDrawerCommand.Execute(null);
        Assert.False(viewModel.IsDrawerExpanded);
        Assert.Equal(36, viewModel.DrawerHeight);
        Assert.False(viewModel.IsDrawerContentVisible);
    }

    [Fact]
    public void SelectDrawerTabCommand_ValidTab_UpdatesVisiblePanel()
    {
        var viewModel = CreateViewModel();
        viewModel.SelectDrawerTabCommand.Execute("JSON");
        Assert.Equal("JSON", viewModel.SelectedDrawerTab);
        Assert.False(viewModel.IsProblemsPanelVisible);
        Assert.True(viewModel.IsJsonPanelVisible);
        Assert.False(viewModel.IsOutputPanelVisible);
    }

    [Fact]
    public void ProblemFilterChanged_ErrorFilter_ShowsOnlyErrors()
    {
        var session = new TestContentSession(
        [
            Problem(ContentProblemSeverity.Error, "network.server.money"),
            Problem(ContentProblemSeverity.Warning, "network.server.warning"),
            Problem(ContentProblemSeverity.Info, "network.server.info")
        ]);
        var viewModel = new DrawerViewModel(new WorkspaceViewModel(), session);

        viewModel.ProblemFilter = "Error";

        Assert.Single(viewModel.FilteredProblems);
        Assert.Equal(ContentProblemSeverity.Error, viewModel.FilteredProblems[0].Severity);
        Assert.Single(viewModel.ProblemGroups);
        Assert.Equal(ContentProblemSeverity.Error, viewModel.ProblemGroups[0].Severity);
        Assert.Equal("1 error · 1 warning · 1 info", viewModel.ProblemSummary);
    }

    [Fact]
    public void ProblemsChanged_UpdatesDrawerCollectionAndSummary()
    {
        var session = new TestContentSession([Problem(ContentProblemSeverity.Error, "network.error")]);
        var viewModel = new DrawerViewModel(new WorkspaceViewModel(), session);

        session.NotifyProblemsChanged([Problem(ContentProblemSeverity.Warning, "network.warning")]);

        Assert.Single(viewModel.Problems);
        Assert.Equal(ContentProblemSeverity.Warning, viewModel.Problems[0].Severity);
        Assert.Equal("0 errors · 1 warning · 0 info", viewModel.ProblemSummary);
    }

    [Fact]
    public void SelectProblemCommand_NetworkProblem_NavigatesWorkspaceToItem()
    {
        var problem = new ContentProblem(ContentProblemSeverity.Error, "network.server.money", "network",
            "C:/Content/network.json", "home", "servers[0].maximumMoney", "Invalid maximum money.");
        var session = new TestContentSession([problem]);
        var workspace = new WorkspaceViewModel();
        var viewModel = new DrawerViewModel(workspace, session);

        viewModel.SelectProblemCommand.Execute(problem);

        Assert.Equal("Servers", workspace.SelectedCategory);
        Assert.Equal("home", workspace.SelectedRow?.Id);
        Assert.Equal(problem.Path, workspace.SelectedProblemPath);
    }


    [Fact]
    public void OutputChanged_ReceivesOperationEntries()
    {
        var session = new TestContentSession([]);
        var viewModel = new DrawerViewModel(new WorkspaceViewModel(), session);

        session.NotifyOutputChanged(new ContentOutputEntry(
            DateTimeOffset.UtcNow, "Published", "network: Published successfully."));

        var entry = Assert.Single(viewModel.OutputEntries);
        Assert.Equal("Published", entry.Category);
        Assert.Contains("network", entry.Message);
    }

    private static ContentProblem Problem(ContentProblemSeverity severity, string code) =>
        new(severity, code, "network", "C:/Content/network.json", null, "servers[0].hostname", code);

    private sealed class TestContentSession(IReadOnlyList<ContentProblem> problems) : IContentSessionService
    {
        public event EventHandler? SessionChanged { add { } remove { } }
        public event EventHandler? ProblemsChanged;
        public event EventHandler? OutputChanged;
        public ContentEditorLoadResult LoadResult { get; } =
            new(new ContentEditorRoot("C:/Content", "sample", "1.0.0"), []);
        public ContentWorkingCopy WorkingCopy { get; } = new(
            new ContentEditorLoadResult(new ContentEditorRoot("C:/Content", "sample", "1.0.0"), []));
        public bool HasChanges => false;
        public IReadOnlyList<NetworkContentValidationError> NetworkValidationErrors => [];
        public IReadOnlyList<ContentProblem> Problems { get; private set; } = problems;
        public IReadOnlyList<ContentOutputEntry> OutputEntries { get; private set; } = [];

        public void OpenPackage(string manifestPath) => throw new NotSupportedException();

        public void NotifyProblemsChanged(IReadOnlyList<ContentProblem> updated)
        {
            Problems = updated;
            ProblemsChanged?.Invoke(this, EventArgs.Empty);
        }

        public void NotifyOutputChanged(ContentOutputEntry entry)
        {
            OutputEntries = [entry];
            OutputChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
