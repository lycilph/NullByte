using NullByte.Content.Network;
using NullByte.ContentEditor.Services.Content;
using NullByte.ContentEditor.ViewModels.Workspace;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Tests.ViewModels.Workspace;

public sealed class NetworkDetailViewModelTests
{
    [Fact]
    public void ServerFieldChanged_UpdatesSharedWorkingCopyAndMarksItemDirty()
    {
        var session = CreateSession();
        var detail = new NetworkDetailViewModel(session, () => { });
        detail.Select(ServerRow("edge-kiosk"));

        detail.MaximumMoney = "9000";

        var network = CurrentNetwork(session);
        Assert.Equal(9000, Assert.Single(network.Servers, server => server.Hostname == "edge-kiosk").MaximumMoney);
        Assert.True(session.WorkingCopy.GetFile("network").IsDirty);
        Assert.Contains("edge-kiosk", session.WorkingCopy.GetFile("network").DirtyItemIds);
    }

    [Fact]
    public void ServerPortOptions_ExposeSupportedPortsAndUpdateWorkingCopy()
    {
        var session = CreateSession();
        var detail = new NetworkDetailViewModel(session, () => { });
        detail.Select(ServerRow("edge-kiosk"));

        Assert.Equal(new[] { "ssh", "ftp", "smtp", "http", "sql" }, detail.PortOptions.Select(option => option.Name));
        Assert.True(detail.PortOptions.Single(option => option.Name == "ssh").IsSelected);
        Assert.All(detail.PortOptions.Where(option => option.Name != "ssh"), option => Assert.False(option.IsSelected));

        detail.PortOptions.Single(option => option.Name == "smtp").IsSelected = true;
        detail.PortOptions.Single(option => option.Name == "ssh").IsSelected = false;

        Assert.Equal(new[] { "smtp" }, Assert.Single(CurrentNetwork(session).Servers,
            server => server.Hostname == "edge-kiosk").Ports);
    }

    [Fact]
    public void ConnectionEndpointChanged_UsesTypedServerChoicesAndUpdatesWorkingCopy()
    {
        var session = CreateSession();
        var detail = new NetworkDetailViewModel(session, () => { });
        detail.Select(ConnectionRow("home → edge-kiosk"));

        Assert.Equal(new[] { "edge-kiosk", "home", "isolated-node" }, detail.AvailableServers);
        detail.ConnectionTo = "isolated-node";

        Assert.Contains(CurrentNetwork(session).Connections,
            edge => edge.From == "home" && edge.To == "isolated-node");
        Assert.True(session.WorkingCopy.GetFile("network").IsDirty);
    }

    [Fact]
    public void CloneAsNew_ServerGeneratesUniqueSlugAndAddsDraft()
    {
        var session = CreateSession();
        var detail = new NetworkDetailViewModel(session, () => { });
        detail.Select(ServerRow("edge-kiosk"));

        detail.CloneAsNewCommand.Execute(null);

        var network = CurrentNetwork(session);
        var clone = Assert.Single(network.Servers, server => server.Hostname == "edge-kiosk-copy");
        Assert.False(clone.IsHomeServer);
        Assert.False(clone.HasRootAccess);
        Assert.Contains("edge-kiosk-copy", session.WorkingCopy.GetFile("network").DirtyItemIds);
    }

    [Fact]
    public void DuplicateHostname_IsRejectedWithoutChangingWorkingCopy()
    {
        var session = CreateSession();
        var detail = new NetworkDetailViewModel(session, () => { });
        detail.Select(ServerRow("edge-kiosk"));

        detail.Hostname = "home";

        Assert.Equal("edge-kiosk", Assert.Single(CurrentNetwork(session).Servers,
            server => server.Hostname == "edge-kiosk").Hostname);
        Assert.Contains("already in use", detail.ValidationMessage);
    }

    [Fact]
    public void ServerSelection_ExposesNavigableInboundAndOutboundConnections()
    {
        var session = CreateSession();
        (string Category, string ItemId)? destination = null;
        var detail = new NetworkDetailViewModel(session, () => { },
            (category, itemId) => destination = (category, itemId));
        detail.Select(ServerRow("edge-kiosk"));

        var relationship = Assert.Single(detail.RelatedItems);
        Assert.Equal("Connections", relationship.Category);
        Assert.Equal("home → edge-kiosk", relationship.ItemId);
        Assert.Equal("Inbound connection", relationship.Relationship);

        relationship.NavigateCommand.Execute(null);

        Assert.Equal(("Connections", "home → edge-kiosk"), destination);
    }

    [Fact]
    public void ConnectionSelection_ExposesNavigableEndpointServers()
    {
        var session = CreateSession();
        (string Category, string ItemId)? destination = null;
        var detail = new NetworkDetailViewModel(session, () => { },
            (category, itemId) => destination = (category, itemId));
        detail.Select(ConnectionRow("home → edge-kiosk"));

        Assert.Equal(new[] { "home", "edge-kiosk" }, detail.RelatedItems.Select(item => item.ItemId));
        Assert.Equal("Source endpoint", detail.RelatedItems[0].Relationship);
        Assert.Equal("Destination endpoint", detail.RelatedItems[1].Relationship);

        detail.RelatedItems[1].NavigateCommand.Execute(null);

        Assert.Equal(("Servers", "edge-kiosk"), destination);
    }

    private static CatalogRow ServerRow(string id) =>
        new(id, "", "", "", "Server", "", "", "", "", "", "", "", "", "{}");

    private static CatalogRow ConnectionRow(string id) =>
        new(id, "", "", "", "Connection", "", "", "", "", "", "", "", "", "{}");

    private static NetworkContentDefinition CurrentNetwork(TestContentSession session) =>
        (NetworkContentDefinition)session.WorkingCopy.GetFile("network").CurrentDefinition!;

    private static TestContentSession CreateSession()
    {
        var network = new NetworkContentDefinition
        {
            Servers =
            [
                new ServerDefinition { Hostname = "home", IsHomeServer = true, MinimumSecurity = 1, StartingSecurity = 1 },
                new ServerDefinition { Hostname = "edge-kiosk", MaximumMoney = 5000, StartingMoney = 2500,
                    BaseDifficulty = 2, MinimumSecurity = 1, StartingSecurity = 2, RequiredHackingLevel = 3,
                    MaximumRam = 4, Ports = ["ssh"], RequiredPorts = 1 },
                new ServerDefinition { Hostname = "isolated-node", MaximumMoney = 1000, StartingMoney = 500,
                    MinimumSecurity = 1, StartingSecurity = 1, RequiredHackingLevel = 2, MaximumRam = 2 }
            ],
            Connections = [new ConnectionDefinition { From = "home", To = "edge-kiosk" }]
        };
        var loadResult = new ContentEditorLoadResult(
            new ContentEditorRoot("C:/Content", "sample.network", "1.0.0"),
            [new ContentFileSnapshot("network", "C:/Content/network.json", network, null)]);
        return new TestContentSession(loadResult);
    }

    private sealed class TestContentSession(ContentEditorLoadResult loadResult) : IContentSessionService
    {
        public event EventHandler? SessionChanged;
        public event EventHandler? ProblemsChanged
        {
            add { }
            remove { }
        }
        public ContentEditorLoadResult LoadResult { get; } = loadResult;
        public ContentWorkingCopy WorkingCopy { get; } = new(loadResult);
        public bool HasChanges => WorkingCopy.HasChanges;
        public IReadOnlyList<NetworkContentValidationError> NetworkValidationErrors =>
            ContentEditorStore.ValidateNetwork((NetworkContentDefinition)WorkingCopy.GetFile("network").CurrentDefinition!);
        public void OpenPackage(string manifestPath) => throw new NotSupportedException();
        public void NotifySessionChanged() => SessionChanged?.Invoke(this, EventArgs.Empty);
    }
}
