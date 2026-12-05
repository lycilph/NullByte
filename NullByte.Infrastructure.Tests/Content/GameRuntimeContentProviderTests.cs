using NullByte.Core.Content;
using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class GameRuntimeContentProviderTests
{
    [Fact]
    public async Task LoadAsync_MapsValidatedAuthoredNetworkToCoreRuntimeDefinitions()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(
            directory.GetFilePath("manifest.json"),
            """{"formatVersion":1,"contentId":"nullbyte.test","contentVersion":"2.1.0","network":"network.json","progression":"progression.json"}""",
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            directory.GetFilePath("network.json"),
            """
            {
              "servers": [
                {
                  "hostname": "home",
                  "maximumMoney": 0,
                  "startingMoney": 0,
                  "baseDifficulty": 0,
                  "minimumSecurity": 1,
                  "startingSecurity": 1,
                  "requiredHackingLevel": 0,
                  "growthParameter": 0,
                  "maximumRam": 8,
                  "hasRootAccess": true,
                  "ports": [],
                  "requiredPorts": 0
                },
                {
                  "hostname": "remote",
                  "maximumMoney": 1000,
                  "startingMoney": 125,
                  "baseDifficulty": 2,
                  "minimumSecurity": 2,
                  "startingSecurity": 3,
                  "requiredHackingLevel": 1,
                  "growthParameter": 10,
                  "maximumRam": 16,
                  "hasRootAccess": false,
                  "ports": [],
                  "requiredPorts": 0
                }
              ],
              "connections": [{ "from": "home", "to": "remote" }]
            }
            """,
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            directory.GetFilePath("progression.json"),
            """{"capabilities":[{"id":"capability.files","name":"File access","description":"Manage files"}],"systems":[],"milestones":[],"programs":[]}""",
            TestContext.Current.CancellationToken);

        var provider = new GameRuntimeContentProvider(new GameContentLoader(directory.Path));

        var content = await provider.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("nullbyte.test", content.ContentId);
        Assert.Equal("2.1.0", content.ContentVersion);
        Assert.Equal(2, content.Servers.Count);
        var remote = Assert.Single(content.Servers, server => server.Hostname == "remote");
        Assert.Equal(1000m, remote.MaximumMoney);
        Assert.Equal(125m, remote.StartingMoney);
        Assert.Equal(2, remote.MinimumSecurity);
        Assert.Equal(3, remote.StartingSecurity);
        Assert.Equal(16, remote.MaximumRam);
        Assert.False(remote.HasRootAccess);
        Assert.Equal(new GameRuntimeConnectionDefinition("home", "remote"), Assert.Single(content.Connections));
    }
}
