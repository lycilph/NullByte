using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Conditions;
using NullByte.Core.Facts;
using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class ProgramCatalogProviderTests
{
    [Fact]
    public void Load_AuthoredProgressionContent_MapsProgramsAndLegacyCommandProgression()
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
        Assert.Equal(39, catalog.Progression.Capabilities.Length);
        Assert.Empty(catalog.Progression.Systems);
        Assert.Equal(10, catalog.Progression.Milestones.Count(milestone => milestone.GrantedCapabilityIds.Length > 0));
        Assert.True(catalog.Progression.FindCapability("player.inspect")!.InitiallyAvailable);
        Assert.Contains(catalog.Progression.Milestones, milestone =>
            milestone.Id == "tutorial.status.used" && milestone.GrantedCapabilityIds.Contains("network.scan"));
        Assert.Contains(catalog.Progression.Milestones, milestone =>
            milestone.Id == "tutorial.network.first-connection" && milestone.GrantedCapabilityIds.Contains("server.root-access"));
        Assert.Contains(catalog.Progression.Milestones, milestone =>
            milestone.Id == "tutorial.network.first-hack" && milestone.GrantedCapabilityIds.Contains("files.navigation"));
        Assert.Contains(catalog.Progression.Milestones, milestone =>
            milestone.Id == "tutorial.files.first-created" && milestone.GrantedCapabilityIds.Contains("scripts.execute"));
        Assert.Contains(catalog.Progression.Milestones, milestone =>
            milestone.Id == "tutorial.expansion.first-script" && milestone.GrantedCapabilityIds.Contains("scripts.inspect"));
        Assert.Contains(catalog.Progression.Milestones, milestone => milestone.Id == "tutorial.expansion.first-script" && milestone.GrantedCapabilityIds.Contains("botnet.purchase"));
        Assert.Contains(catalog.Progression.Milestones, milestone => milestone.Id == "tutorial.expansion.first-botnet-node" && milestone.GrantedCapabilityIds.Contains("cloud.purchase"));
        Assert.Contains(catalog.Progression.Milestones, milestone => milestone.Id == "tutorial.expansion.first-backdoor" && milestone.GrantedCapabilityIds.Contains("factions.inspect"));
    }

    [Fact]
    public async Task Load_AuthoredMilestoneAndProgramConditions_MapsProgressionRuntimeCatalog()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(directory.GetFilePath("progression.json"), """
            {
              "capabilities": [
                {
                  "id": "network.scan",
                  "name": "Network scan",
                  "description": "Scan adjacent servers.",
                  "initiallyAvailable": true
                }
              ],
              "systems": [
                {
                  "id": "network",
                  "name": "Network",
                  "description": "Network capabilities.",
                  "capabilityIds": ["network.scan"]
                }
              ],
              "milestones": [
                {
                  "id": "tutorial.scan",
                  "name": "First scan",
                  "description": "Discover the local network.",
                  "factId": "server.hack-completed",
                  "filters": [
                    { "field": "succeeded", "operator": "equals", "value": true }
                  ],
                  "grantedCapabilityIds": ["network.scan"]
                }
              ],
              "programs": [
                {
                  "id": "program.scan",
                  "name": "Scanner",
                  "description": "A test program.",
                  "price": 10,
                  "purchaseCondition": {
                    "type": "milestoneCompleted",
                    "milestoneId": "tutorial.scan"
                  },
                  "grantedCapabilityIds": ["network.scan"]
                }
              ]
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

        var capability = Assert.Single(catalog.Progression.Capabilities);
        Assert.True(capability.InitiallyAvailable);
        var system = Assert.Single(catalog.Progression.Systems);
        Assert.Equal(["network.scan"], system.CapabilityIds);
        var milestone = Assert.Single(catalog.Progression.Milestones);
        Assert.Equal("server.hack-completed", milestone.FactId);
        Assert.Equal(FactPayloadFilterOperator.Equals, Assert.Single(milestone.Filters).Operator);
        Assert.Equal(["network.scan"], milestone.GrantedCapabilityIds);
        Assert.IsType<MilestoneCompletedGameCondition>(Assert.Single(catalog.Offers).PurchaseCondition);
    }

    [Fact]
    public async Task Load_MilestoneFilterReferencesUnknownFactField_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(directory.GetFilePath("progression.json"), """
            {
              "capabilities": [],
              "systems": [],
              "milestones": [
                {
                  "id": "test.milestone",
                  "name": "Test",
                  "description": "Test milestone",
                  "factId": "server.hack-completed",
                  "filters": [
                    { "field": "missing", "operator": "equals", "value": true }
                  ]
                }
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

        Assert.Contains("missing", exception.Message, StringComparison.Ordinal);
        Assert.Contains("not declared", exception.Message, StringComparison.OrdinalIgnoreCase);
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
