using NullByte.Core.Gameplay;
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
        Assert.Equal(NullByte.Domain.Networking.ServerPort.Ssh, ProgramCatalog.GetOpensPort("brutessh"));
        Assert.Equal(NullByte.Domain.Networking.ServerPort.Ftp, ProgramCatalog.GetOpensPort("ftpcrack"));
        Assert.Equal(NullByte.Domain.Networking.ServerPort.Smtp, ProgramCatalog.GetOpensPort("relaysmtp"));
        Assert.Equal(NullByte.Domain.Networking.ServerPort.Http, ProgramCatalog.GetOpensPort("httpworm"));
        Assert.Equal(NullByte.Domain.Networking.ServerPort.Sql, ProgramCatalog.GetOpensPort("sqlinject"));
        Assert.Single(catalog.Find("nuke")!.GrantedCapabilityIds);
    }
}
