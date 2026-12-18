using NullByte.ContentEditor.Services.Navigation;
using NullByte.Content.Network;
using NullByte.ContentEditor.Services.Content;
using NullByte.ContentEditor.Services.Dialogs;
using NullByte.Infrastructure.ContentEditing;
using NullByte.ContentEditor.ViewModels.Drawer;
using NullByte.ContentEditor.ViewModels.Graph;
using NullByte.ContentEditor.ViewModels.Overview;
using NullByte.ContentEditor.ViewModels.Publish;
using NullByte.ContentEditor.ViewModels.Shell;
using NullByte.ContentEditor.ViewModels.Wizards;
using NullByte.ContentEditor.ViewModels.Workspace;

namespace NullByte.ContentEditor.Tests.ViewModels.Shell;

public sealed class ShellViewModelTests
{
    private static ShellViewModel CreateViewModel() => new(
        new WorkspaceViewModel(), new GraphViewModel(), new WizardsViewModel(), new OverviewViewModel(),
        new PublishViewModel(), new DrawerViewModel(new WorkspaceViewModel()), new NavigationService());

    [Fact]
    public void PublishButton_ValidationChanges_UpdatesLabelAndErrorState()
    {
        var session = new FakeContentSessionService(hasChanges: true);
        session.Problems.Add(new(ContentProblemSeverity.Error, "test.error", "network", "network.json",
            "server-a", "servers[0].hostname", "Invalid hostname."));
        session.Problems.Add(new(ContentProblemSeverity.Error, "test.error", "network", "network.json",
            "server-b", "servers[1].hostname", "Invalid hostname."));
        var publish = new PublishViewModel(session);
        var workspace = new WorkspaceViewModel();
        var viewModel = new ShellViewModel(workspace, new GraphViewModel(), new WizardsViewModel(),
            new OverviewViewModel(), publish, new DrawerViewModel(workspace), new NavigationService(), session);

        Assert.Equal("Publish · 2 errors", viewModel.PublishButtonLabel);
        Assert.True(viewModel.HasPublishErrors);

        session.Problems.RemoveAt(1);
        session.RaiseProblemsChanged();

        Assert.Equal("Publish · 1 error", viewModel.PublishButtonLabel);
        Assert.True(viewModel.HasPublishErrors);

        session.Problems.Clear();
        session.RaiseProblemsChanged();

        Assert.Equal("Publish", viewModel.PublishButtonLabel);
        Assert.False(viewModel.HasPublishErrors);
    }

    [Fact]
    public void NavigateCommand_ValidSurface_UpdatesActiveSurface()
    {
        var navigation = new NavigationService();
        var workspace = new WorkspaceViewModel();
        var viewModel = new ShellViewModel(workspace, new GraphViewModel(), new WizardsViewModel(),
            new OverviewViewModel(), new PublishViewModel(), new DrawerViewModel(workspace), navigation);

        viewModel.NavigateCommand.Execute("Graph");

        Assert.Equal("Graph", viewModel.CurrentSurface);
        Assert.Equal("Graph", navigation.CurrentSurface);
        Assert.IsType<GraphViewModel>(viewModel.ActiveSurface);
    }

    [Fact]
    public void NavigateCommand_WizardSurface_SelectsWizardsViewModel()
    {
        var viewModel = CreateViewModel();

        viewModel.NavigateCommand.Execute("Wizards");

        Assert.IsType<WizardsViewModel>(viewModel.ActiveSurface);
    }

    [Fact]
    public void NavigateCommand_OverviewAndPublish_SelectsMatchingViewModels()
    {
        var viewModel = CreateViewModel();

        viewModel.NavigateCommand.Execute("Overview");
        Assert.IsType<OverviewViewModel>(viewModel.ActiveSurface);

        viewModel.NavigateCommand.Execute("Publish");
        Assert.IsType<PublishViewModel>(viewModel.ActiveSurface);
    }

    [Fact]
    public void NavigateCommand_UnknownSurface_RejectsNavigation()
    {
        var viewModel = CreateViewModel();

        Assert.Throws<ArgumentOutOfRangeException>(() => viewModel.NavigateCommand.Execute("Unknown"));
        Assert.Equal("Workspace", viewModel.CurrentSurface);
        Assert.IsType<WorkspaceViewModel>(viewModel.ActiveSurface);
    }

    [Fact]
    public async Task OpenContentPackageCommand_DirtySessionAndCancel_PreservesCurrentSession()
    {
        var session = new FakeContentSessionService(hasChanges: true);
        var dialogs = new FakeDialogService("C:/Packages/next/manifest.json", confirmDiscard: false);
        var workspace = new WorkspaceViewModel();
        var viewModel = new ShellViewModel(workspace, new GraphViewModel(), new WizardsViewModel(),
            new OverviewViewModel(), new PublishViewModel(), new DrawerViewModel(workspace),
            new NavigationService(), session, dialogs);

        await viewModel.OpenContentPackageCommand.ExecuteAsync(null);

        Assert.Equal(0, session.OpenCalls);
        Assert.Equal(1, dialogs.ConfirmationCalls);
        Assert.Equal(0, dialogs.MessageCalls);
    }

    [Fact]
    public async Task OpenContentPackageCommand_DirtySessionAndConfirm_OpensSelectedManifest()
    {
        var session = new FakeContentSessionService(hasChanges: true);
        var dialogs = new FakeDialogService("C:/Packages/next/manifest.json", confirmDiscard: true);
        var workspace = new WorkspaceViewModel();
        var viewModel = new ShellViewModel(workspace, new GraphViewModel(), new WizardsViewModel(),
            new OverviewViewModel(), new PublishViewModel(), new DrawerViewModel(workspace),
            new NavigationService(), session, dialogs);

        await viewModel.OpenContentPackageCommand.ExecuteAsync(null);

        Assert.Equal(1, session.OpenCalls);
        Assert.Equal("C:/Packages/next/manifest.json", session.LastManifestPath);
        Assert.Equal(1, dialogs.ConfirmationCalls);
    }

    private sealed class FakeContentSessionService(bool hasChanges) : IContentSessionService
    {
        public event EventHandler? SessionChanged;
        public event EventHandler? ProblemsChanged
        {
            add { }
            remove { }
        }
        public ContentEditorLoadResult LoadResult { get; } = new(
            new ContentEditorRoot("C:/Packages/current", "nullbyte.current", "1.0.0"), []);
        public ContentWorkingCopy WorkingCopy { get; } = new(new ContentEditorLoadResult(
            new ContentEditorRoot("C:/Packages/current", "nullbyte.current", "1.0.0"), []));
        public bool HasChanges => hasChanges;
        public IReadOnlyList<NetworkContentValidationError> NetworkValidationErrors => [];
        public List<ContentProblem> Problems { get; } = [];
        IReadOnlyList<ContentProblem> IContentSessionService.Problems => Problems;
        public int OpenCalls { get; private set; }
        public string? LastManifestPath { get; private set; }

        public void RaiseProblemsChanged() => ProblemsChanged?.Invoke(this, EventArgs.Empty);

        public void OpenPackage(string manifestPath)
        {
            OpenCalls++;
            LastManifestPath = manifestPath;
            SessionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class FakeDialogService(string? manifestPath, bool confirmDiscard) : IDialogService
    {
        public int ConfirmationCalls { get; private set; }
        public int MessageCalls { get; private set; }
        public Task<string?> SelectManifestAsync() => Task.FromResult(manifestPath);
        public Task<bool> ConfirmDiscardChangesAsync()
        {
            ConfirmationCalls++;
            return Task.FromResult(confirmDiscard);
        }
        public Task ShowMessageAsync(string title, string message)
        {
            MessageCalls++;
            return Task.CompletedTask;
        }
        public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(true);
    }

    [Fact]
    public void SelectCategoryCommand_ValidCategory_UpdatesWorkspaceSelection()
    {
        var workspace = new WorkspaceViewModel();
        var viewModel = new ShellViewModel(workspace, new GraphViewModel(), new WizardsViewModel(), new OverviewViewModel(), new PublishViewModel(), new DrawerViewModel(workspace), new NavigationService());

        workspace.SelectCategoryCommand.Execute("Connections");

        Assert.Equal("Connections", workspace.SelectedCategory);
    }
}
