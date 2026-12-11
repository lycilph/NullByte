using System.Text.Json;
using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class BalanceConfigProviderTests
{
    [Fact]
    public void Load_AuthoredContent_MapsEveryBalanceValue()
    {
        var balance = new BalanceConfigProvider().Load();

        Assert.Equal(76, balance.Values.Count);
        Assert.Equal(10, balance.Values["FactionWorkReputationPerSecond"]);
        Assert.Equal(975, balance.Values["FactionReputationSkillDivisor"]);
        Assert.Equal(0.9, balance.Values["FactionFieldWorkFactor"]);
        Assert.Equal(0.8, balance.Values["FactionSecurityWorkFactor"]);
        Assert.Equal(1, balance.Values["FactionWorkExperiencePerSecond"]);
        Assert.Equal(1, balance.Values["FactionReputationMultiplier"]);
        Assert.Equal(0.01, balance.Values["FavorReputationBonusPerPoint"]);
        Assert.Equal(1.75, balance.Values["HackChanceSkillFactor"]);
        Assert.Equal(5, balance.Values["CloudServerMaxCount"]);
        Assert.Equal(100_000, balance.Values["CloudServerBaseCost"]);
        Assert.Equal(1.5, balance.Values["BotnetProductionPerLevel"]);
        Assert.Equal(200, balance.Values["BotnetMaxLevel"]);
        Assert.Equal(0.8, balance.Values["UnfocusedRewardFactor"]);
        Assert.Equal(975, balance.Values["JobReputationSkillDivisor"]);
    }

    [Fact]
    public async Task Load_CommentedContent_LoadsEveryBalanceValue()
    {
        using var directory = new TemporaryDirectory();
        var content = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Content", "balance.json"),
            TestContext.Current.CancellationToken);
        var commentedContent = content.Replace(
            "{",
            "{\n  // JSON comments are ignored by the balance content reader.",
            StringComparison.Ordinal);
        var manifestPath = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(manifestPath, """{ "contentId": "nullbyte.test", "contentVersion": "1.0.0", "balance": "balance.json" }""", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("balance.json"), commentedContent, TestContext.Current.CancellationToken);

        var balance = new BalanceConfigProvider(manifestPath).Load();

        Assert.Equal(76, balance.Values.Count);
    }

    [Fact]
    public async Task Load_ManifestReferencesBalanceFile_UsesDeclaredFile()
    {
        using var directory = new TemporaryDirectory();
        var content = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Content", "balance.json"),
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("custom-balance.json"), content, TestContext.Current.CancellationToken);
        var manifestPath = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(manifestPath, """
            { "contentId": "nullbyte.test", "contentVersion": "1.0.0", "balance": "custom-balance.json" }
            """, TestContext.Current.CancellationToken);

        var balance = new BalanceConfigProvider(manifestPath).Load();

        Assert.Equal(1.5, balance.Values["BotnetProductionPerLevel"]);
    }

    [Fact]
    public async Task Load_MissingBalanceEntry_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        var manifestPath = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(manifestPath, """{ "contentId": "nullbyte.test", "contentVersion": "1.0.0" }""", TestContext.Current.CancellationToken);

        var exception = Assert.Throws<InvalidDataException>(() => new BalanceConfigProvider(manifestPath).Load());

        Assert.Contains("balance", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Load_MissingBalanceValue_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        var manifestPath = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(manifestPath, """{ "contentId": "nullbyte.test", "contentVersion": "1.0.0", "balance": "balance.json" }""", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("balance.json"), """{ "hackChanceSkillFactor": 1.75 }""", TestContext.Current.CancellationToken);

        var exception = Assert.Throws<InvalidDataException>(() => new BalanceConfigProvider(manifestPath).Load());

        Assert.Contains("hackingChanceMultiplier", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Load_NegativeBalanceValue_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        var manifestPath = directory.GetFilePath("manifest.json");
        var content = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Content", "balance.json"),
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(manifestPath, """{ "contentId": "nullbyte.test", "contentVersion": "1.0.0", "balance": "balance.json" }""", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("balance.json"), content.Replace(
            "\"hackChanceSkillFactor\": 1.75",
            "\"hackChanceSkillFactor\": -1.0",
            StringComparison.Ordinal), TestContext.Current.CancellationToken);

        var exception = Assert.Throws<InvalidDataException>(() => new BalanceConfigProvider(manifestPath).Load());

        Assert.Contains("hackChanceSkillFactor", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Load_BalancePathEscapingContentDirectory_ThrowsInvalidDataException()
    {
        using var directory = new TemporaryDirectory();
        var contentDirectory = Path.Combine(directory.Path, "Content");
        Directory.CreateDirectory(contentDirectory);
        var manifestPath = Path.Combine(contentDirectory, "manifest.json");
        await File.WriteAllTextAsync(manifestPath, """{ "contentId": "nullbyte.test", "contentVersion": "1.0.0", "balance": "../balance.json" }""", TestContext.Current.CancellationToken);

        Assert.Throws<InvalidDataException>(() => new BalanceConfigProvider(manifestPath).Load());
    }

    [Fact]
    public async Task Load_MalformedBalanceJson_ThrowsJsonException()
    {
        using var directory = new TemporaryDirectory();
        var manifestPath = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(manifestPath, """{ "contentId": "nullbyte.test", "contentVersion": "1.0.0", "balance": "balance.json" }""", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(directory.GetFilePath("balance.json"), "{ not valid json", TestContext.Current.CancellationToken);

        Assert.ThrowsAny<JsonException>(() => new BalanceConfigProvider(manifestPath).Load());
    }
}
