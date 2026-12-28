using NullByte.ScriptApi;
using System.Reflection;

namespace NullByte.Scripting.Tests.Compilation;

public sealed class ScriptApiContractTests
{
    [Fact]
    public void IScriptApi_DeclaresRestoredStructuredSurface()
    {
        var properties = typeof(IScriptApi).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                "Activities", "Args", "Augmentations", "Botnet", "Cloud", "Factions",
                "Files", "Network", "Player", "Process", "Server", "Storage"
            ],
            properties);
        var methods = typeof(IScriptApi).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.DeclaringType == typeof(IScriptApi) && !method.IsSpecialName)
            .Select(method => method.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(["Print", "SleepAsync"], methods);
    }

    [Fact]
    public void RamCostMetadata_MatchesLegacyCostTable()
    {
        AssertCosts(typeof(IScriptApi), new()
        {
            ["Storage"] = 0.1,
            ["Print"] = 0.1,
            ["SleepAsync"] = 0.1,
        });
        AssertCosts(typeof(IScriptPlayerApi), new()
        {
            ["GetSkillsAsync"] = 0.1,
        });
        AssertCosts(typeof(IScriptServerApi), new()
        {
            ["HackAsync"] = 1.7,
            ["GrowAsync"] = 1.7,
            ["WeakenAsync"] = 1.7,
            ["BackdoorAsync"] = 1.7,
            ["NukeAsync"] = 0.05,
            ["OpenPortAsync"] = 0.05,
            ["GetServerMoneyAvailableAsync"] = 0.1,
            ["GetServerMaxMoneyAsync"] = 0.1,
            ["GetServerSecurityLevelAsync"] = 0.1,
            ["GetServerMinSecurityLevelAsync"] = 0.1,
            ["GetServerRequiredHackingLevelAsync"] = 0.1,
            ["GetServerNumPortsRequiredAsync"] = 0.1,
            ["GetServerPortsAsync"] = 0.1,
            ["GetServerMaxRamAsync"] = 0.1,
            ["GetServerUsedRamAsync"] = 0.1,
            ["HasRootAccessAsync"] = 0.1,
        });
        AssertCosts(typeof(IScriptNetworkApi), new()
        {
            ["ScanAsync"] = 0.2,
            ["ConnectAsync"] = 0.5,
        });
        AssertCosts(typeof(IScriptProcessApi), new()
        {
            ["RunAsync"] = 1.0,
            ["ExecAsync"] = 1.3,
            ["PsAsync"] = 0.2,
            ["Kill"] = 0.5,
            ["KillAll"] = 0.5,
            ["ScriptRunningAsync"] = 1.0,
            ["GetScriptRamAsync"] = 0.1,
        });
        AssertCosts(typeof(IScriptFilesApi), new()
        {
            ["ListAsync"] = 0.2,
            ["ReadAsync"] = 0.2,
            ["WriteAsync"] = 0.5,
            ["DeleteAsync"] = 0.6,
            ["MoveAsync"] = 0.1,
            ["CopyAsync"] = 0.6,
        });
        AssertCosts(typeof(IScriptActivitiesApi), new()
        {
            ["WorkAsync"] = 2.0,
            ["StudyAsync"] = 2.0,
            ["TrainAsync"] = 2.0,
            ["CrimeAsync"] = 2.0,
            ["StopAsync"] = 1.0,
            ["GetStatusAsync"] = 1.0,
            ["GetSkillLevelAsync"] = 0.1,
            ["GetCrimeChanceAsync"] = 0.5,
            ["GetReputationAsync"] = 0.5,
            ["GetJobAsync"] = 0.5,
            ["GetCrimesAsync"] = 0.2,
            ["GetCoursesAsync"] = 0.2,
            ["GetCompaniesAsync"] = 0.2,
        });
        AssertCosts(typeof(IScriptFactionsApi), new()
        {
            ["GetFactionsAsync"] = 0.2,
            ["GetInvitationsAsync"] = 0.2,
            ["GetJoinedAsync"] = 0.2,
            ["GetInfoAsync"] = 0.5,
            ["GetReputationAsync"] = 0.3,
            ["GetFavorAsync"] = 0.3,
        });
        AssertCosts(typeof(IScriptAugmentationsApi), new()
        {
            ["GetAugmentationsAsync"] = 0.2,
            ["GetInstalledAsync"] = 0.2,
            ["GetQueuedAsync"] = 0.2,
            ["GetOfferedAsync"] = 0.3,
            ["GetInfoAsync"] = 0.5,
            ["GetPriceAsync"] = 0.3,
            ["GetReputationRequirementAsync"] = 0.3,
            ["GetInstallCountAsync"] = 0.1,
        });
        AssertCosts(typeof(IScriptBotnetApi), new()
        {
            ["NumberOfNodesAsync"] = 0.5,
            ["PurchaseNodeAsync"] = 0.5,
            ["GetNodeStatsAsync"] = 0.5,
            ["GetNextNodeCostAsync"] = 0.5,
            ["GetLevelUpgradeCostAsync"] = 0.5,
            ["GetRamUpgradeCostAsync"] = 0.5,
            ["GetCoreUpgradeCostAsync"] = 0.5,
            ["UpgradeLevelAsync"] = 0.5,
            ["UpgradeRamAsync"] = 0.5,
            ["UpgradeCoreAsync"] = 0.5,
        });
        AssertCosts(typeof(IScriptCloudApi), new()
        {
            ["GetServersAsync"] = 0.5,
            ["GetServerAsync"] = 0.2,
            ["GetServerCostAsync"] = 0.2,
            ["GetUpgradeCostAsync"] = 0.2,
            ["PurchaseAsync"] = 1.0,
            ["UpgradeAsync"] = 1.0,
            ["RenameAsync"] = 0.5,
        });
    }

    private static void AssertCosts(Type interfaceType, Dictionary<string, double> expected)
    {
        var members = interfaceType.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(member => member is PropertyInfo || member is MethodInfo method && !method.IsSpecialName)
            .Where(member => member is not PropertyInfo property || property.GetIndexParameters().Length == 0);

        foreach (var member in members)
        {
            var attribute = member.GetCustomAttribute<RamCostAttribute>();
            if (expected.TryGetValue(member.Name, out var cost))
            {
                Assert.NotNull(attribute);
                Assert.Equal(cost, attribute.Cost, precision: 6);
            }
            else
            {
                // Player.Money is a direct snapshot read and intentionally has no RAM cost.
                Assert.Null(attribute);
            }
        }

        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), members.Select(member => member.Name).Where(expected.ContainsKey).Order(StringComparer.Ordinal));
    }
}
