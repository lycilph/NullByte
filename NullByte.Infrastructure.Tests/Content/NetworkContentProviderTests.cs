using NullByte.Core.Gameplay.Catalogs;
using NullByte.Infrastructure.Content;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class NetworkContentProviderTests
{
    [Fact]
    public async Task Load_ValidNetworkContent_MapsToCoreInitialNetworkDefinition()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"NullByte-{Guid.NewGuid():D}");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "network.json");
        var manifestPath = Path.Combine(directory, "manifest.json");

        try
        {
            await File.WriteAllTextAsync(path, """
                {
                  "servers": [
                    {
                      "hostname": "home",
                      "maximumMoney": 0,
                      "startingMoney": 0,
                      "minimumSecurity": 1,
                      "startingSecurity": 1,
                      "maximumRam": 8,
                      "hasRootAccess": true,
                      "isHomeServer": true
                    },
                    {
                      "hostname": "target",
                      "maximumMoney": 1000,
                      "startingMoney": 500,
                      "minimumSecurity": 1,
                      "startingSecurity": 1,
                      "maximumRam": 4,
                      "hasRootAccess": false
                    }
                  ],
                  "connections": [{ "from": "home", "to": "target" }]
                }
                """, TestContext.Current.CancellationToken);

            await File.WriteAllTextAsync(manifestPath, """
                { "contentId": "nullbyte.test", "contentVersion": "1.0.0", "network": "network.json" }
                """, TestContext.Current.CancellationToken);

            var definition = new NetworkContentProvider(manifestPath).Load();

            Assert.Equal(2, definition.Servers.Count);
            Assert.True(definition.Servers[0].IsHomeServer);
            Assert.False(definition.Servers[1].IsHomeServer);
            Assert.Equal("target", definition.Servers[1].Hostname);
            Assert.Equal(500m, definition.Servers[1].StartingMoney);
            Assert.Equal(
                new InitialConnectionDefinition("home", "target"),
                Assert.Single(definition.Connections));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Load_InvalidNetworkContent_ThrowsInvalidDataException()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"NullByte-{Guid.NewGuid():D}");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "network.json");
        var manifestPath = Path.Combine(directory, "manifest.json");

        try
        {
            await File.WriteAllTextAsync(path, """{ "servers": [{ "hostname": "", "maximumMoney": 0, "startingMoney": 0, "minimumSecurity": 1, "startingSecurity": 1, "maximumRam": 8 }], "connections": [] }""", TestContext.Current.CancellationToken);

            await File.WriteAllTextAsync(manifestPath, """
                { "contentId": "nullbyte.test", "contentVersion": "1.0.0", "network": "network.json" }
                """, TestContext.Current.CancellationToken);

            Assert.Throws<InvalidDataException>(() => new NetworkContentProvider(manifestPath).Load());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
