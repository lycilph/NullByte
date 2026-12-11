using NullByte.Core.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Infrastructure.Content;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class ProgramCatalogProviderTests
{
    [Fact]
    public void Load_AuthoredProgressionContent_MapsProgramsAndTemporaryPortActions()
    {
        var catalog = new ProgramCatalogProvider().Load();

        Assert.Equal(7, catalog.Offers.Length);
        Assert.Equal(500m, catalog.Find("network-map")!.Price);
        Assert.Equal(1_000m, catalog.Find("brutessh")!.Price);
        Assert.Equal(ServerPort.Ssh, catalog.Find("brutessh")!.OpensPort);
        Assert.Equal(ServerPort.Ftp, catalog.Find("ftpcrack")!.OpensPort);
        Assert.Equal(ServerPort.Smtp, catalog.Find("relaysmtp")!.OpensPort);
        Assert.Equal(ServerPort.Http, catalog.Find("httpworm")!.OpensPort);
        Assert.Equal(ServerPort.Sql, catalog.Find("sqlinject")!.OpensPort);
        Assert.Single(catalog.Find("nuke")!.GrantedCapabilityIds);
    }
}
