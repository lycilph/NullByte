using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameDynamicViewTests
{
    [Fact]
    public void Create_ProjectsFrequentlyChangingValues_WithoutStableWorldCollections()
    {
        var homeId = new ServerId(Guid.NewGuid());
        var remoteId = new ServerId(Guid.NewGuid());
        var network = new Network();
        network.AddServer(new Server(homeId, "home", 0, 0, 1, 1, 8, hasRootAccess: true));
        network.AddServer(new Server(remoteId, "remote", 100, 1_000, 2, 2, 4));
        network.Connect(homeId, remoteId);

        var player = new Player(25m, homeId);
        player.DiscoverServer(remoteId);
        player.Skills.AddExperience(SkillKind.Hacking, 42);
        var state = new GameState(player, network, DateTimeOffset.UtcNow);
        state.FileSystem.WriteFile(homeId, "scripts/tool.cs", "Print(1);");

        state.Botnet.RecordEarnings(12.5);
        state.Factions.AddReputation("ghostline", 125.5);

        var balance = new BalanceConfig();
        var skillFormulas = new SkillFormulas(balance);
        var view = GameDynamicViewFactory.Create(
            state,
            [],
            skillFormulas,
            ActivityCatalog.Empty,
            new ActivityFormulas(balance, skillFormulas));

        Assert.Equal(25m, view.PlayerMoney);
        Assert.Equal(2, view.DiscoveredServerCount);
        Assert.Equal(42, view.SkillExperience[nameof(SkillKind.Hacking)]);
        Assert.Equal(
            skillFormulas.CalculateLevel(SkillKind.Hacking, player.Skills.GetExperience(SkillKind.Hacking)),
            view.SkillLevels[nameof(SkillKind.Hacking)]);
        Assert.Empty(view.Operations);
        Assert.Equal(12.5, view.BotnetTotalEarned);
        Assert.Equal(125.5, view.FactionReputation["ghostline"]);


        var propertyNames = typeof(GameDynamicView).GetProperties().Select(property => property.Name);
        Assert.DoesNotContain("Servers", propertyNames);
        Assert.DoesNotContain("Files", propertyNames);
        Assert.DoesNotContain("CurrentServerId", propertyNames);
        Assert.DoesNotContain("CurrentDirectory", propertyNames);
        Assert.DoesNotContain("Botnet", propertyNames);
        Assert.Contains("BotnetTotalEarned", propertyNames);
        Assert.DoesNotContain("TotalEarned", propertyNames);
    }
}
