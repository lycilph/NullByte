using NullByte.Core.Gameplay;
using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;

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

    [Fact]
    public async Task Load_UnknownMilestoneFactId_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(directory.GetFilePath("progression.json"), """
            {
              "capabilities": [],
              "systems": [],
              "milestones": [
                { "id": "test.milestone", "name": "Test", "description": "Test milestone", "factId": "missing.fact" }
              ],
              "programs": []
            }
            """, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("manifest.json"), """
            {
              "contentId": "nullbyte.test",
              "contentVersion": "1.0.0",
              "progression": "progression.json"
            }
            """, TestContext.Current.CancellationToken);

        var exception = Assert.Throws<InvalidDataException>(() =>
            new ProgramCatalogProvider(new ContentManifestProvider(directory.GetFilePath("manifest.json"))).Load());

        Assert.Contains("missing.fact", exception.Message, StringComparison.Ordinal);
        Assert.Contains("not registered", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Load_KnownMilestoneFactId_AcceptsAuthoredProgression()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(directory.GetFilePath("progression.json"), """
            {
              "capabilities": [],
              "systems": [],
              "milestones": [
                { "id": "test.milestone", "name": "Test", "description": "Test milestone", "factId": "server.hack-completed" }
              ],
              "programs": []
            }
            """, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("manifest.json"), """
            {
              "contentId": "nullbyte.test",
              "contentVersion": "1.0.0",
              "progression": "progression.json"
            }
            """, TestContext.Current.CancellationToken);

        var catalog = new ProgramCatalogProvider(
            new ContentManifestProvider(directory.GetFilePath("manifest.json"))).Load();

        Assert.Empty(catalog.Offers);
    }
}
