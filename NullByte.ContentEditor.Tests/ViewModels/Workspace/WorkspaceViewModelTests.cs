using NullByte.Content.Network;
using NullByte.Content.Progression;
using NullByte.ContentEditor.Services.Content;
using NullByte.ContentEditor.ViewModels.Workspace;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Tests.ViewModels.Workspace;

public sealed class WorkspaceViewModelTests
{
    [Fact]
    public void Constructor_LoadsRepresentativeServersAndSelectsFirstRow()
    {
        var viewModel = new WorkspaceViewModel();

        Assert.Equal("Servers", viewModel.SelectedCategory);
        Assert.NotEmpty(viewModel.FilteredRows);
        Assert.Same(viewModel.FilteredRows[0], viewModel.SelectedRow);
        Assert.Equal($"{viewModel.FilteredRows.Count} items", viewModel.ResultCountText);
    }

    [Fact]
    public void SearchTextChanged_FiltersCurrentCatalogAndUpdatesSelection()
    {
        var viewModel = new WorkspaceViewModel();

        viewModel.SearchText = "harbor";

        Assert.Equal(new[] { "harbor", "joesguns", "ledgerline", "tidelane-exchange" },
            viewModel.FilteredRows.Select(row => row.Id));
        Assert.Equal("harbor", viewModel.SelectedRow?.Id);
        Assert.Equal("4 items", viewModel.ResultCountText);
    }

    [Fact]
    public void SelectCategoryCommand_ChangesCatalogAndClearsSearch()
    {
        var viewModel = new WorkspaceViewModel
        {
            SearchText = "harbor"
        };

        viewModel.SelectCategoryCommand.Execute("Connections");

        Assert.Equal("Connections", viewModel.SelectedCategory);
        Assert.Equal(string.Empty, viewModel.SearchText);
        Assert.NotEmpty(viewModel.FilteredRows);
        Assert.Contains("network.json", viewModel.CatalogSubtitle);
    }

    [Fact]
    public void Constructor_WithContentSession_UsesLoadedNetworkDefinitions()
    {
        var session = CreateSession();
        var viewModel = new WorkspaceViewModel(session);

        Assert.Equal(new[] { "edge-kiosk", "home", "isolated-node" }, viewModel.FilteredRows.Select(row => row.Id));
        Assert.DoesNotContain(viewModel.FilteredRows, row => row.Id == "n00dles");

        viewModel.SelectCategoryCommand.Execute("Connections");

        Assert.Single(viewModel.FilteredRows);
        Assert.Equal("home → edge-kiosk", viewModel.FilteredRows[0].Id);
    }

    [Fact]
    public void Constructor_WithContentSession_ShowsSerializedSelectedServerDefinition()
    {
        var session = CreateSession();
        var viewModel = new WorkspaceViewModel(session);

        Assert.Contains("\"hostname\": \"edge-kiosk\"", viewModel.SelectedJsonPreview);
        Assert.Contains("\"maximumMoney\": 5000", viewModel.SelectedJsonPreview);
        Assert.Contains("no unpublished changes", viewModel.JsonPreviewStatus);
    }

    [Fact]
    public void DetailEdit_UpdatesJsonPreviewFromWorkingCopyWithoutChangingOriginalDefinition()
    {
        var session = CreateSession();
        var viewModel = new WorkspaceViewModel(session);

        viewModel.Detail.MaximumMoney = "9000";

        Assert.Contains("\"maximumMoney\": 9000", viewModel.SelectedJsonPreview);
        Assert.Contains("Unpublished working-copy draft", viewModel.JsonPreviewStatus);
        var draft = session.WorkingCopy.GetFile("network");
        var original = Assert.IsType<NetworkContentDefinition>(draft.OriginalDefinition);
        var current = Assert.IsType<NetworkContentDefinition>(draft.CurrentDefinition);
        Assert.Equal(5000, original.Servers.Single(server => server.Hostname == "edge-kiosk").MaximumMoney);
        Assert.Equal(9000, current.Servers.Single(server => server.Hostname == "edge-kiosk").MaximumMoney);
    }

    [Fact]
    public void SelectCategoryCommand_NetworkConnection_ShowsSerializedConnectionDefinition()
    {
        var viewModel = new WorkspaceViewModel(CreateSession());

        viewModel.SelectCategoryCommand.Execute("Connections");

        Assert.Contains("\"from\": \"home\"", viewModel.SelectedJsonPreview);
        Assert.Contains("\"to\": \"edge-kiosk\"", viewModel.SelectedJsonPreview);
    }

    [Fact]
    public void NetworkFacetChanged_FiltersServersByExposedPorts()
    {
        var viewModel = new WorkspaceViewModel(CreateSession());

        viewModel.NetworkFacet = "With ports";

        Assert.Single(viewModel.FilteredRows);
        Assert.Equal("edge-kiosk", viewModel.FilteredRows[0].Id);
    }

    [Fact]
    public void NetworkFacetChanged_FiltersOrphanedServers()
    {
        var viewModel = new WorkspaceViewModel(CreateSession());

        viewModel.NetworkFacet = "Orphaned";

        Assert.Single(viewModel.FilteredRows);
        Assert.Equal("isolated-node", viewModel.FilteredRows[0].Id);
    }

    [Fact]
    public void NetworkSortChanged_SortsServersByMoneyAndDirection()
    {
        var viewModel = new WorkspaceViewModel(CreateSession());

        viewModel.NetworkSort = "Money";

        Assert.Equal("home", viewModel.FilteredRows[0].Id);

        viewModel.SortDescending = true;

        Assert.Equal("edge-kiosk", viewModel.FilteredRows[0].Id);
    }

    [Fact]
    public void Constructor_WithDirtyNetworkItem_ShowsDraftIndicator()
    {
        var session = CreateSession();
        session.WorkingCopy.GetFile("network").MarkItemDirty("edge-kiosk");

        var viewModel = new WorkspaceViewModel(session);

        var row = Assert.Single(viewModel.FilteredRows, item => item.Id == "edge-kiosk");
        Assert.True(row.IsDraft);
        Assert.Contains("Draft", row.State);
    }

    [Fact]
    public void Constructor_WithInvalidNetworkItem_ShowsValidationIndicator()
    {
        var session = CreateSession(invalidGateway: true);
        var viewModel = new WorkspaceViewModel(session);

        var row = Assert.Single(viewModel.FilteredRows, item => item.Id == "edge-kiosk");

        Assert.StartsWith("✕", row.Validation);
    }

    [Fact]
    public void NavigateToProblem_ServerProblem_SelectsItsCatalogItem()
    {
        var session = CreateSession(invalidGateway: true);
        var viewModel = new WorkspaceViewModel(session);
        var problem = Assert.Single(session.Problems);

        viewModel.NavigateToProblem(problem);

        Assert.Equal("Servers", viewModel.SelectedCategory);
        Assert.Equal("edge-kiosk", viewModel.SelectedRow?.Id);
        Assert.Contains(viewModel.SelectedProblems, item => item.Path == problem.Path);
        Assert.Equal(problem.Path, viewModel.SelectedProblemPath);
    }

    [Fact]
    public void ProblemsChanged_RefreshesCatalogValidationAndSelectedProblems()
    {
        var session = CreateSession();
        var viewModel = new WorkspaceViewModel(session);
        Assert.Empty(viewModel.SelectedProblems);

        session.WorkingCopy.GetFile("network").ReplaceDefinition(CreateNetwork(invalidGateway: true), "edge-kiosk");
        session.NotifyProblemsChanged();

        Assert.StartsWith("✕", Assert.Single(viewModel.FilteredRows, row => row.Id == "edge-kiosk").Validation);
        Assert.NotEmpty(viewModel.SelectedProblems);
    }

    [Fact]
    public void SessionChanged_RefreshesNetworkCatalog()
    {
        var session = CreateSession();
        var viewModel = new WorkspaceViewModel(session);
        var replacement = CreateNetwork() with
        {
            Servers = [.. CreateNetwork().Servers, new ServerDefinition { Hostname = "new-node" }]
        };
        session.WorkingCopy.GetFile("network").ReplaceDefinition(replacement, "new-node");

        session.NotifySessionChanged();

        Assert.Contains(viewModel.FilteredRows, row => row.Id == "new-node");
    }

    [Fact]
    public void SelectCategoryCommand_CapabilitiesAndPrograms_ProjectsLoadedProgressionDefinitions()
    {
        var network = CreateNetwork();
        var progression = new ProgressionContentDefinition
        {
            Capabilities =
            [
                new CapabilityDefinition { Id = "cap.inspect", Name = "Inspect", Description = "Inspect data." }
            ],
            Programs =
            [
                new ProgramDefinition
                {
                    Id = "tool.inspect",
                    Name = "Inspection tool",
                    Price = 1250,
                    GrantedCapabilityIds = ["cap.inspect"]
                }
            ]
        };
        var loadResult = new ContentEditorLoadResult(
            new ContentEditorRoot("C:/Content", "sample.progression", "1.0.0"),
            [
                new ContentFileSnapshot("network", "C:/Content/network.json", network, null),
                new ContentFileSnapshot("progression", "C:/Content/progression.json", progression, null)
            ]);
        var viewModel = new WorkspaceViewModel(new TestContentSession(loadResult));

        viewModel.SelectCategoryCommand.Execute("Capabilities");

        var capability = Assert.Single(viewModel.FilteredRows);
        Assert.Equal("cap.inspect", capability.Id);
        Assert.Equal("Inspect", capability.Primary);
        Assert.Equal("1 grant/reference(s)", capability.References);

        viewModel.SelectCategoryCommand.Execute("Programs");

        var program = Assert.Single(viewModel.FilteredRows);
        Assert.Equal("tool.inspect", program.Id);
        Assert.Equal("Inspection tool", program.Primary);
        Assert.Equal("$1,250", program.Secondary);
        Assert.Equal("1 capability grant(s)", program.References);
    }

    [Fact]
    public void SelectCategoryCommand_SystemsAndMilestones_ProjectsLoadedProgressionDefinitions()
    {
        var progression = new ProgressionContentDefinition
        {
            Capabilities = [new CapabilityDefinition { Id = "cap.scan", Name = "Network scan" }],
            Systems = [new SystemDefinition { Id = "system.network", Name = "Network", CapabilityIds = ["cap.scan"] }],
            Milestones =
            [
                new MilestoneDefinition
                {
                    Id = "milestone.first-scan",
                    Name = "First scan",
                    FactId = "network.servers-discovered",
                    GrantedCapabilityIds = ["cap.scan"]
                }
            ]
        };
        var loadResult = new ContentEditorLoadResult(
            new ContentEditorRoot("C:/Content", "sample.progression", "1.0.0"),
            [
                new ContentFileSnapshot("network", "C:/Content/network.json", CreateNetwork(), null),
                new ContentFileSnapshot("progression", "C:/Content/progression.json", progression, null)
            ]);
        var viewModel = new WorkspaceViewModel(new TestContentSession(loadResult));

        viewModel.SelectCategoryCommand.Execute("Systems");

        var system = Assert.Single(viewModel.FilteredRows);
        Assert.Equal("system.network", system.Id);
        Assert.Equal("Network", system.Primary);
        Assert.Equal("1 capability(ies)", system.References);

        viewModel.SelectCategoryCommand.Execute("Milestones");

        var milestone = Assert.Single(viewModel.FilteredRows);
        Assert.Equal("milestone.first-scan", milestone.Id);
        Assert.Equal("network.servers-discovered", milestone.Primary);
        Assert.Equal("1 capability grant(s)", milestone.References);
    }

    [Fact]
    public void SelectCategoryCommand_Milestones_DoesNotFallBackToSampleRowsWhenProgressionIsUnavailable()
    {
        var viewModel = new WorkspaceViewModel(CreateSession());

        viewModel.SelectCategoryCommand.Execute("Milestones");

        Assert.Empty(viewModel.FilteredRows);
    }

    [Fact]
    public void SelectCategoryCommand_ResolvesTypeSpecificCatalogPresentation()
    {
        var viewModel = new WorkspaceViewModel();

        viewModel.SelectCategoryCommand.Execute("Capabilities");

        Assert.Equal("Capabilities", viewModel.CurrentCatalog?.Category);
        Assert.Equal("Progression", viewModel.CurrentCatalog?.Group);
        Assert.NotEmpty(viewModel.CurrentCatalog!.Columns);
        Assert.NotEmpty(viewModel.CurrentDetailSections);
        Assert.Equal("Id", viewModel.SelectedSortId);
    }

    [Fact]
    public void SelectCategoryCommand_ResolvesPresentationForEveryInScopeCatalog()
    {
        var viewModel = new WorkspaceViewModel();

        foreach (var definition in CatalogDefinitionRegistry.All)
        {
            viewModel.SelectCategoryCommand.Execute(definition.Category);

            Assert.Same(definition, viewModel.CurrentCatalog);
            Assert.NotEmpty(viewModel.CurrentDetailSections);
            Assert.NotEmpty(definition.Columns);
        }
    }

    [Fact]
    public void SelectedSortIdChanged_PreservesSelectedItemForNonNetworkCatalog()
    {
        var viewModel = new WorkspaceViewModel();
        viewModel.SelectCategoryCommand.Execute("Capabilities");
        viewModel.SelectedRow = viewModel.FilteredRows.Single(row => row.Id == "network.scan");

        viewModel.SelectedSortId = "Primary";

        Assert.Equal("network.scan", viewModel.SelectedRow?.Id);
    }

    [Fact]
    public void SelectedFilterIdChanged_FiltersDraftsForNonNetworkCatalog()
    {
        var viewModel = new WorkspaceViewModel();
        viewModel.SelectCategoryCommand.Execute("Capabilities");

        viewModel.SelectedFilterId = "Drafts";

        var row = Assert.Single(viewModel.FilteredRows);
        Assert.Equal("market.inspect", row.Id);
    }

    [Fact]
    public void SelectedSortIdChanged_SortsNonNetworkCatalogBySelectedColumn()
    {
        var viewModel = new WorkspaceViewModel();
        viewModel.SelectCategoryCommand.Execute("Capabilities");

        viewModel.SelectedSortId = "Primary";

        Assert.Equal(
            new[] { "market.inspect", "network.scan", "server.root-access" },
            viewModel.FilteredRows.Select(row => row.Id));
    }

    [Fact]
    public void SelectCategoryCommand_SystemsResolvesDedicatedCatalogEvenWhenEmpty()
    {
        var viewModel = new WorkspaceViewModel();

        viewModel.SelectCategoryCommand.Execute("Systems");

        Assert.Equal("Systems", viewModel.CurrentCatalog?.Category);
        Assert.NotEmpty(viewModel.CurrentCatalog!.Columns);
        Assert.Empty(viewModel.FilteredRows);
    }

    private static TestContentSession CreateSession(bool invalidGateway = false)
    {
        var network = CreateNetwork(invalidGateway);
        var loadResult = new ContentEditorLoadResult(
            new ContentEditorRoot("C:/Content", "sample.network", "1.0.0"),
            [new ContentFileSnapshot("network", "C:/Content/network.json", network, null)]);
        return new TestContentSession(loadResult);
    }

    private static NetworkContentDefinition CreateNetwork(bool invalidGateway = false) => new()
    {
        Servers =
        [
            new ServerDefinition
            {
                Hostname = "home",
                IsHomeServer = true,
                MaximumMoney = 0,
                StartingMoney = 0,
                MinimumSecurity = 1,
                StartingSecurity = 1,
                RequiredHackingLevel = 1,
                Ports = [],
                RequiredPorts = 0
            },
            new ServerDefinition
            {
                Hostname = "edge-kiosk",
                MaximumMoney = 5000,
                StartingMoney = 2500,
                BaseDifficulty = invalidGateway ? -1 : 2,
                MinimumSecurity = 1,
                StartingSecurity = 2,
                RequiredHackingLevel = 3,
                MaximumRam = 4,
                Ports = ["ssh"],
                RequiredPorts = 1
            },
            new ServerDefinition
            {
                Hostname = "isolated-node",
                MaximumMoney = 1000,
                StartingMoney = 500,
                MinimumSecurity = 1,
                StartingSecurity = 1,
                RequiredHackingLevel = 2,
                MaximumRam = 2,
                Ports = [],
                RequiredPorts = 0
            }
        ],
        Connections = [new ConnectionDefinition { From = "home", To = "edge-kiosk" }]
    };

    private sealed class TestContentSession(ContentEditorLoadResult loadResult) : IContentSessionService
    {
        public event EventHandler? SessionChanged;
        public event EventHandler? ProblemsChanged;
        public ContentEditorLoadResult LoadResult { get; } = loadResult;
        public ContentWorkingCopy WorkingCopy { get; } = new(loadResult);
        public bool HasChanges => WorkingCopy.HasChanges;
        public IReadOnlyList<NetworkContentValidationError> NetworkValidationErrors =>
            ContentEditorStore.ValidateNetwork((NetworkContentDefinition)WorkingCopy.GetFile("network").CurrentDefinition!);
        public IReadOnlyList<ContentProblem> Problems => NetworkValidationErrors.Select(error =>
        {
            string? itemId = null;
            if (error.Path.StartsWith("servers[1]", StringComparison.Ordinal))
                itemId = "edge-kiosk";
            else if (error.Path.StartsWith("servers[0]", StringComparison.Ordinal))
                itemId = "home";
            return new ContentProblem(ContentProblemSeverity.Error, error.Code, "network", "C:/Content/network.json",
                itemId, error.Path, error.Message);
        }).ToArray();

        public void OpenPackage(string manifestPath) => throw new NotSupportedException();

        public void NotifySessionChanged() => SessionChanged?.Invoke(this, EventArgs.Empty);
        public void NotifyProblemsChanged() => ProblemsChanged?.Invoke(this, EventArgs.Empty);
    }
}
