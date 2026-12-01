using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Formulas;
using NullByte.Core.World;

namespace NullByte.Core.Tests.World;

public sealed class InitialGameStateFactoryIntegrationTests
{
    [Fact]
    public void Create_DefaultsToTutorialMode()
    {
        var gameState = InitialGameStateFactory.Create();

        Assert.Equal(NarrativeProgressionMode.Tutorial, gameState.Narrative.Mode);
    }

    [Fact]
    public void Create_CanStartInFreeplayMode()
    {
        var gameState = InitialGameStateFactory.Create(NarrativeProgressionMode.Freeplay);

        Assert.Equal(NarrativeProgressionMode.Freeplay, gameState.Narrative.Mode);
    }

    [Fact]
    public void Create_SeedsFirstNarrativeDiscoveryFile()
    {
        var gameState = InitialGameStateFactory.Create();

        Assert.True(gameState.FileSystem.TryReadFile(
            "n00dles",
            "etc/system/profile.cfg",
            out var content));
        Assert.Contains("project=NX-17", content);
        Assert.Contains("runtime=NB-0001", content);

        Assert.True(gameState.FileSystem.TryReadFile(
            "datavault",
            "var/archive/worker-pool.cfg",
            out var workerPoolContent));
        Assert.Contains("name=ORPHEUS", workerPoolContent);
        Assert.Contains("instances=4", workerPoolContent);

        Assert.True(gameState.FileSystem.TryReadFile(
            "neurocore",
            "var/log/runtime/dispatch-archive.log",
            out var dispatchTraceContent));
        Assert.Contains("dispatcher=ORPHEUS", dispatchTraceContent);
        Assert.Contains("result=DEFERRED", dispatchTraceContent);
    }

    [Fact]
    public void Create_CreatesValidExpandedWorld()
    {
        // Act
        var gameState = InitialGameStateFactory.Create();

        // Assert
        Assert.NotNull(gameState);
        Assert.NotNull(gameState.Player);
        Assert.NotNull(gameState.Network);

        // M2 calls for a small network of roughly 10-15 servers.
        Assert.InRange(gameState.Network.Servers.Count, 10, 15);

        // The player must start somewhere that actually exists.
        var currentServer = gameState.Network.GetServer(gameState.Player.CurrentServerId);

        Assert.NotNull(currentServer);

        foreach (var server in gameState.Network.Servers)
        {
            Assert.False(string.IsNullOrWhiteSpace(server.Hostname));

            Assert.True(server.MaximumMoney >= 0);
            Assert.InRange(server.Money, 0, server.MaximumMoney);

            Assert.True(server.MinimumSecurity > 0);
            Assert.True(server.Security >= server.MinimumSecurity);

            Assert.True(server.RequiredHackingLevel >= 1);
            Assert.True(server.GrowthParameter > 0);
            Assert.True(server.MaximumRam >= 0);
            Assert.InRange(server.UsedRam, 0, server.MaximumRam);
        }
    }

    [Fact]
    public void Create_AllServersAreReachableFromStartingServer()
    {
        // Arrange
        var gameState = InitialGameStateFactory.Create();

        var startHostname = gameState.Network.GetServer(gameState.Player.CurrentServerId).Hostname;

        // Act
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Queue<string>();

        visited.Add(startHostname);
        pending.Enqueue(startHostname);

        while (pending.Count > 0)
        {
            var hostname = pending.Dequeue();

            foreach (var neighbor in gameState.Network.GetNeighbors(hostname))
            {
                if (visited.Add(neighbor.Hostname))
                    pending.Enqueue(neighbor.Hostname);
            }
        }

        // Assert
        Assert.Equal(gameState.Network.Servers.Count, visited.Count);
    }

    [Fact]
    public void Create_ServerLevelRequirementsAreReachableThroughNormalProgression()
    {
        // Arrange
        var gameState = InitialGameStateFactory.Create();

        var requiredLevels = gameState.Network.Servers
            .Select(server => server.RequiredHackingLevel)
            .Distinct()
            .OrderBy(level => level)
            .ToArray();

        var balance = new BalanceConfig();
        var formulas = new SkillFormulas(balance);
        var ops = new ServerOperationFormulas(balance, formulas);

        var server = gameState.Network.GetServer("n00dles");
        var experience = ops.CalculateHackingExperience(server);

        // Act
        var hackingLevel = formulas.CalculateLevel(SkillKind.Hacking, gameState.Player.Skills.GetExperience(SkillKind.Hacking));
        var reachedLevels = new HashSet<int> { hackingLevel };

        const int maximumHackCount = 110_000;

        for (var hack = 0; hack < maximumHackCount; hack++)
        {
            gameState.Player.Skills.AddExperience(SkillKind.Hacking, experience);

            hackingLevel = formulas.CalculateLevel(SkillKind.Hacking, gameState.Player.Skills.GetExperience(SkillKind.Hacking));
            reachedLevels.Add(hackingLevel);
        }

        // Assert
        foreach (var requiredLevel in requiredLevels)
            Assert.Contains(requiredLevel, reachedLevels);
    }

    [Fact]
    public void Create_HighestServerLevelIsReachableWithinReasonableNumberOfHacks()
    {
        // Arrange
        var gameState = InitialGameStateFactory.Create();
        var balance = new BalanceConfig();
        var formulas = new SkillFormulas(balance);
        var ops = new ServerOperationFormulas(balance, formulas);

        var highestRequiredLevel = gameState.Network.Servers.Max(server => server.RequiredHackingLevel);

        const int maximumReasonableHackCount = 110_000;

        var server = gameState.Network.GetServer("n00dles");
        var experience = ops.CalculateHackingExperience(server);

        // Act
        var hackCount = 0;
        var hackingLevel = formulas.CalculateLevel(SkillKind.Hacking, gameState.Player.Skills.GetExperience(SkillKind.Hacking));

        while (hackingLevel < highestRequiredLevel &&
               hackCount < maximumReasonableHackCount)
        {
            gameState.Player.Skills.AddExperience(SkillKind.Hacking, experience);
            hackingLevel = formulas.CalculateLevel(SkillKind.Hacking, gameState.Player.Skills.GetExperience(SkillKind.Hacking));

            hackCount++;
        }

        // Assert
        Assert.True(
            hackingLevel >= highestRequiredLevel,
            $"The highest server requires hacking level {highestRequiredLevel}, " +
            $"but after {hackCount} successful hacks the player only reached " +
            $"level {hackingLevel}.");
    }
}