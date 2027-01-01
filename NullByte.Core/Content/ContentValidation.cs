using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Skills;
using System.Collections.Immutable;

namespace NullByte.Core.Content;

public enum ContentValidationSeverity
{
    Warning,
    Error
}

/// <summary>
/// One structured validation finding produced by Core content validation. Sections use
/// logical content groups; JSON paths are relative to the file that owns the content type.
/// </summary>
public sealed record ContentValidationDiagnostic(
    ContentValidationSeverity Severity,
    string Code,
    string Message,
    string Section,
    string? DefinitionId = null,
    string? JsonPath = null,
    bool IsRangeError = false,
    string? ParameterName = null);

public static class ContentValidation
{
    public static IReadOnlyList<ContentValidationDiagnostic> Validate(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        var collector = new IssueCollector();

        if (!Enum.IsDefined(setup.Mode))
            collector.Error("content.setup.invalid", $"Unknown progression mode '{setup.Mode}'.", "setup", parameterName: nameof(GameSetup.Mode));

        if (setup.Balance is null)
            collector.Error("content.field.required", "Balance configuration is required.", "balance");
        else
            ValidateBalance(setup.Balance, collector);

        if (setup.Content is null)
            collector.Error("content.field.required", "Game content is required.", "manifest");
        else
        {
            var hostnames = setup.Servers
                .Where(server => server is not null && !string.IsNullOrWhiteSpace(server.Hostname))
                .Select(server => server.Hostname)
                .ToArray();
            ValidateContent(setup.Content, hostnames, collector);
        }

        ValidateInitialUnlocks(setup.InitialUnlocks, collector);
        ValidateSetupAndNetwork(setup, collector);

        return collector.ToArray();
    }

    public static IReadOnlyList<ContentValidationDiagnostic> Validate(
        GameContent content,
        IReadOnlyCollection<string>? knownServerHostnames = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        var collector = new IssueCollector();
        ValidateContent(content, knownServerHostnames, collector);
        return collector.ToArray();
    }

    public static IReadOnlyList<ContentValidationDiagnostic> Validate(BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        var collector = new IssueCollector();
        ValidateBalance(balance, collector);
        return collector.ToArray();
    }

    public static void ThrowFirst(IReadOnlyList<ContentValidationDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        var first = diagnostics.FirstOrDefault(diagnostic =>
            diagnostic.Severity == ContentValidationSeverity.Error);
        if (first is null)
            return;

        if (first.IsRangeError)
            throw new ArgumentOutOfRangeException(first.ParameterName, first.Message);
        throw new ArgumentException(first.Message, first.ParameterName);
    }

    private static void ValidateBalance(BalanceConfig balance, IssueCollector collector)
    {
        void NonNegative(string name, double value)
        {
            if (!double.IsFinite(value) || value < 0d)
                collector.Range("content.balance.range", $"{name} must be finite and non-negative.", "balance", JsonPath(name), name);
        }
        void Positive(string name, double value)
        {
            if (!double.IsFinite(value) || value <= 0d)
                collector.Range("content.balance.range", $"{name} must be finite and positive.", "balance", JsonPath(name), name);
        }
        void AtLeastOne(string name, double value)
        {
            if (!double.IsFinite(value) || value < 1d)
                collector.Range("content.balance.range", $"{name} must be finite and at least one.", "balance", JsonPath(name), name);
        }

        NonNegative(nameof(BalanceConfig.HackChanceSkillFactor), balance.HackChanceSkillFactor);
        NonNegative(nameof(BalanceConfig.HackingChanceMultiplier), balance.HackingChanceMultiplier);
        Positive(nameof(BalanceConfig.HackingIntelligenceBonus), balance.HackingIntelligenceBonus);
        Positive(nameof(BalanceConfig.HackBalanceFactor), balance.HackBalanceFactor);
        NonNegative(nameof(BalanceConfig.HackingMoneyMultiplier), balance.HackingMoneyMultiplier);
        NonNegative(nameof(BalanceConfig.HackSecurityIncrease), balance.HackSecurityIncrease);
        Positive(nameof(BalanceConfig.HackTimeMultiplier), balance.HackTimeMultiplier);
        NonNegative(nameof(BalanceConfig.HackDifficultyFactor), balance.HackDifficultyFactor);
        NonNegative(nameof(BalanceConfig.HackDifficultyBase), balance.HackDifficultyBase);
        NonNegative(nameof(BalanceConfig.HackSkillBase), balance.HackSkillBase);
        Positive(nameof(BalanceConfig.HackingSpeedMultiplier), balance.HackingSpeedMultiplier);
        Positive(nameof(BalanceConfig.HackingSkillMultiplier), balance.HackingSkillMultiplier);
        Positive(nameof(BalanceConfig.StrengthSkillMultiplier), balance.StrengthSkillMultiplier);
        Positive(nameof(BalanceConfig.DefenseSkillMultiplier), balance.DefenseSkillMultiplier);
        Positive(nameof(BalanceConfig.DexteritySkillMultiplier), balance.DexteritySkillMultiplier);
        Positive(nameof(BalanceConfig.AgilitySkillMultiplier), balance.AgilitySkillMultiplier);
        Positive(nameof(BalanceConfig.CharismaSkillMultiplier), balance.CharismaSkillMultiplier);
        Positive(nameof(BalanceConfig.SkillLogarithmMultiplier), balance.SkillLogarithmMultiplier);
        NonNegative(nameof(BalanceConfig.SkillExperienceOffset), balance.SkillExperienceOffset);
        NonNegative(nameof(BalanceConfig.SkillLevelOffset), balance.SkillLevelOffset);
        NonNegative(nameof(BalanceConfig.BaseHackingExperience), balance.BaseHackingExperience);
        NonNegative(nameof(BalanceConfig.FailedHackExperienceFactor), balance.FailedHackExperienceFactor);
        NonNegative(nameof(BalanceConfig.HackingExperienceDifficultyFactor), balance.HackingExperienceDifficultyFactor);
        NonNegative(nameof(BalanceConfig.HackingExperienceMultiplier), balance.HackingExperienceMultiplier);
        NonNegative(nameof(BalanceConfig.UnfocusedRewardFactor), balance.UnfocusedRewardFactor);
        if (balance.UnfocusedRewardFactor > 1d)
            collector.Range("content.balance.range", "Unfocused reward factor cannot exceed one.", "balance", JsonPath(nameof(BalanceConfig.UnfocusedRewardFactor)), nameof(BalanceConfig.UnfocusedRewardFactor));
        NonNegative(nameof(BalanceConfig.CrimeExperienceMultiplier), balance.CrimeExperienceMultiplier);
        NonNegative(nameof(BalanceConfig.CrimeFailureExperienceFactor), balance.CrimeFailureExperienceFactor);
        Positive(nameof(BalanceConfig.CrimeSkillDivisor), balance.CrimeSkillDivisor);
        NonNegative(nameof(BalanceConfig.CrimeMoneyMultiplier), balance.CrimeMoneyMultiplier);
        if (balance.ClassCostMultiplier < 0m)
            collector.Range("content.balance.range", "Class cost multiplier must be non-negative.", "balance", JsonPath(nameof(BalanceConfig.ClassCostMultiplier)), nameof(BalanceConfig.ClassCostMultiplier));
        NonNegative(nameof(BalanceConfig.ClassExperienceMultiplier), balance.ClassExperienceMultiplier);
        NonNegative(nameof(BalanceConfig.JobSalaryMultiplier), balance.JobSalaryMultiplier);
        NonNegative(nameof(BalanceConfig.JobExperienceMultiplier), balance.JobExperienceMultiplier);
        NonNegative(nameof(BalanceConfig.JobReputationMultiplier), balance.JobReputationMultiplier);
        Positive(nameof(BalanceConfig.JobReputationSkillDivisor), balance.JobReputationSkillDivisor);
        NonNegative(nameof(BalanceConfig.FactionWorkReputationPerSecond), balance.FactionWorkReputationPerSecond);
        Positive(nameof(BalanceConfig.FactionReputationSkillDivisor), balance.FactionReputationSkillDivisor);
        NonNegative(nameof(BalanceConfig.FactionFieldWorkFactor), balance.FactionFieldWorkFactor);
        NonNegative(nameof(BalanceConfig.FactionSecurityWorkFactor), balance.FactionSecurityWorkFactor);
        NonNegative(nameof(BalanceConfig.FactionWorkExperiencePerSecond), balance.FactionWorkExperiencePerSecond);
        NonNegative(nameof(BalanceConfig.FactionReputationMultiplier), balance.FactionReputationMultiplier);
        NonNegative(nameof(BalanceConfig.FavorReputationBonusPerPoint), balance.FavorReputationBonusPerPoint);
        Positive(nameof(BalanceConfig.FavorReputationBase), balance.FavorReputationBase);
        AtLeastOne(nameof(BalanceConfig.FavorReputationGrowth), balance.FavorReputationGrowth);
        NonNegative(nameof(BalanceConfig.AugmentationPriceMultiplier), balance.AugmentationPriceMultiplier);
        NonNegative(nameof(BalanceConfig.AugmentationReputationMultiplier), balance.AugmentationReputationMultiplier);
        AtLeastOne(nameof(BalanceConfig.AugmentationQueuePriceGrowth), balance.AugmentationQueuePriceGrowth);
        AtLeastOne(nameof(BalanceConfig.RepeatableAugmentationCostGrowth), balance.RepeatableAugmentationCostGrowth);
        NonNegative(nameof(BalanceConfig.GrowSecurityIncrease), balance.GrowSecurityIncrease);
        NonNegative(nameof(BalanceConfig.WeakenSecurityDecrease), balance.WeakenSecurityDecrease);
        Positive(nameof(BalanceConfig.GrowDurationMultiplier), balance.GrowDurationMultiplier);
        Positive(nameof(BalanceConfig.WeakenDurationMultiplier), balance.WeakenDurationMultiplier);
        Positive(nameof(BalanceConfig.BackdoorDurationMultiplier), balance.BackdoorDurationMultiplier);
        Positive(nameof(BalanceConfig.AnalyzeDurationSeconds), balance.AnalyzeDurationSeconds);
        if (balance.AnalyzeDurationSeconds > TimeSpan.MaxValue.TotalSeconds)
            collector.Range("content.balance.range", "Analyze duration must fit in a TimeSpan.", "balance", JsonPath(nameof(BalanceConfig.AnalyzeDurationSeconds)), nameof(BalanceConfig.AnalyzeDurationSeconds));
        NonNegative(nameof(BalanceConfig.ServerBaseGrowthIncrement), balance.ServerBaseGrowthIncrement);
        AtLeastOne(nameof(BalanceConfig.ServerMaximumGrowthRate), balance.ServerMaximumGrowthRate);
        Positive(nameof(BalanceConfig.ServerGrowthMultiplier), balance.ServerGrowthMultiplier);
        NonNegative(nameof(BalanceConfig.BotnetProductionMultiplier), balance.BotnetProductionMultiplier);
        NonNegative(nameof(BalanceConfig.BotnetPurchaseCostMultiplier), balance.BotnetPurchaseCostMultiplier);
        NonNegative(nameof(BalanceConfig.BotnetProductionPerLevel), balance.BotnetProductionPerLevel);
        AtLeastOne(nameof(BalanceConfig.BotnetRamProductionBase), balance.BotnetRamProductionBase);
        NonNegative(nameof(BalanceConfig.BotnetNodeBaseCost), balance.BotnetNodeBaseCost);
        AtLeastOne(nameof(BalanceConfig.BotnetNodeCostGrowth), balance.BotnetNodeCostGrowth);
        NonNegative(nameof(BalanceConfig.BotnetLevelBaseCost), balance.BotnetLevelBaseCost);
        AtLeastOne(nameof(BalanceConfig.BotnetLevelCostGrowth), balance.BotnetLevelCostGrowth);
        NonNegative(nameof(BalanceConfig.BotnetRamBaseCost), balance.BotnetRamBaseCost);
        AtLeastOne(nameof(BalanceConfig.BotnetRamCostGrowth), balance.BotnetRamCostGrowth);
        NonNegative(nameof(BalanceConfig.BotnetCoreBaseCost), balance.BotnetCoreBaseCost);
        AtLeastOne(nameof(BalanceConfig.BotnetCoreCostGrowth), balance.BotnetCoreCostGrowth);
        if (balance.BotnetMaxLevel < 1)
            collector.Range("content.balance.range", "BotnetMaxLevel must be at least one.", "balance", JsonPath(nameof(BalanceConfig.BotnetMaxLevel)), nameof(BalanceConfig.BotnetMaxLevel));
        if (balance.BotnetMaxRam < 1)
            collector.Range("content.balance.range", "BotnetMaxRam must be at least one.", "balance", JsonPath(nameof(BalanceConfig.BotnetMaxRam)), nameof(BalanceConfig.BotnetMaxRam));
        if (balance.BotnetMaxCores < 1)
            collector.Range("content.balance.range", "BotnetMaxCores must be at least one.", "balance", JsonPath(nameof(BalanceConfig.BotnetMaxCores)), nameof(BalanceConfig.BotnetMaxCores));
        if (balance.CloudServerMaxCount < 0)
            collector.Range("content.balance.range", "CloudServerMaxCount must be non-negative.", "balance", JsonPath(nameof(BalanceConfig.CloudServerMaxCount)), nameof(BalanceConfig.CloudServerMaxCount));
        NonNegative(nameof(BalanceConfig.CloudServerBaseCost), balance.CloudServerBaseCost);
        AtLeastOne(nameof(BalanceConfig.CloudServerCostGrowth), balance.CloudServerCostGrowth);
        NonNegative(nameof(BalanceConfig.CloudServerRamUpgradeBaseCost), balance.CloudServerRamUpgradeBaseCost);
        AtLeastOne(nameof(BalanceConfig.CloudServerRamUpgradeCostGrowth), balance.CloudServerRamUpgradeCostGrowth);
        if (balance.StartingMoney < 0m)
            collector.Range("content.balance.range", "Starting money must be non-negative.", "balance", JsonPath(nameof(BalanceConfig.StartingMoney)), nameof(BalanceConfig.StartingMoney));
    }

    private static void ValidateSetupAndNetwork(GameSetup setup, IssueCollector collector)
    {
        if (setup.Servers.IsDefaultOrEmpty)
            collector.Error("content.field.required", "A game setup requires at least one server.", "network", jsonPath: "/servers", parameterName: nameof(GameSetup.Servers));
        if (!setup.HomeServerId.IsValid)
            collector.Error("content.field.invalid", "A home server ID is required.", "network", jsonPath: "/homeServerId", parameterName: nameof(GameSetup.HomeServerId));
        if (!double.IsFinite(setup.StartingHackingExperience) || setup.StartingHackingExperience < 0)
            collector.Range("content.setup.range", "Starting hacking experience must be finite and non-negative.", "setup", "/startingHackingExperience", nameof(GameSetup.StartingHackingExperience));
        if (!VirtualPath.TryNormalizeDirectory(setup.StartingDirectory, out _, out var directoryError))
            collector.Error("content.field.invalid", directoryError, "setup", "/startingDirectory", parameterName: nameof(GameSetup.StartingDirectory));

        var ids = new HashSet<ServerId>();
        var hostnames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!setup.Servers.IsDefault)
        {
            for (var index = 0; index < setup.Servers.Length; index++)
            {
                var server = setup.Servers[index];
                var path = $"/servers/{index}";
                if (server is null)
                {
                    collector.Error("content.null-entry", "Servers cannot contain null values.", "network", jsonPath: path, parameterName: nameof(GameSetup.Servers));
                    continue;
                }
                ValidateServer(server, path, collector);
                if (!ids.Add(server.Id))
                    collector.Error("content.duplicate-id", $"Duplicate server ID '{server.Id}'.", "network", server.Hostname, $"{path}/id", parameterName: nameof(GameSetup.Servers));
                if (!hostnames.Add(server.Hostname ?? string.Empty))
                    collector.Error("content.duplicate-id", $"Duplicate server hostname '{server.Hostname}'.", "network", server.Hostname, $"{path}/hostname", parameterName: nameof(GameSetup.Servers));
            }
        }

        if (!setup.HomeServerId.IsValid || !ids.Contains(setup.HomeServerId))
        {
            if (setup.HomeServerId.IsValid)
                collector.Error("content.reference.missing", $"Home server ID '{setup.HomeServerId}' is not defined in the server list.", "network", jsonPath: "/homeServerId", parameterName: nameof(GameSetup.HomeServerId));
        }

        var links = new HashSet<(ServerId, ServerId)>();
        if (!setup.Connections.IsDefault)
        {
            for (var index = 0; index < setup.Connections.Length; index++)
            {
                var link = setup.Connections[index];
                var path = $"/connections/{index}";
                if (!ids.Contains(link.From) || !ids.Contains(link.To))
                {
                    collector.Error("content.reference.missing", $"Connection '{link.From}' - '{link.To}' references an unknown server.", "network", jsonPath: path, parameterName: nameof(GameSetup.Connections));
                }
                if (link.From == link.To)
                {
                    collector.Error("content.connection.self", $"Server '{link.From}' cannot connect to itself.", "network", jsonPath: path, parameterName: nameof(GameSetup.Connections));
                    continue;
                }
                var pair = link.From.Value.CompareTo(link.To.Value) <= 0
                    ? (link.From, link.To)
                    : (link.To, link.From);
                if (!links.Add(pair))
                {
                    collector.Error("content.connection.duplicate", $"Duplicate connection '{link.From}' - '{link.To}'.", "network", jsonPath: path, parameterName: nameof(GameSetup.Connections));
                }
            }
        }

        if (!setup.Files.IsDefault)
        {
            for (var index = 0; index < setup.Files.Length; index++)
            {
                var file = setup.Files[index];
                var path = $"/files/{index}";
                if (!ids.Contains(file.ServerId))
                    collector.Error("content.reference.missing", $"Initial file '{file.Path}' references unknown server ID '{file.ServerId}'.", "network", jsonPath: $"{path}/serverId", parameterName: nameof(GameSetup.Files));
                if (!VirtualPath.TryNormalizeFile(file.Path, out _, out var error))
                    collector.Error("content.field.invalid", $"Initial file '{file.Path}' is invalid: {error}", "network", jsonPath: $"{path}/path", parameterName: nameof(GameSetup.Files));
                if (file.Content is null)
                    collector.Error("content.field.required", "Initial file content cannot be null.", "network", jsonPath: $"{path}/content", parameterName: nameof(GameSetup.Files));
            }
        }
    }

    private static void ValidateInitialUnlocks(ImmutableArray<string> unlocks, IssueCollector collector)
    {
        if (unlocks.IsDefault)
            return;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < unlocks.Length; index++)
        {
            var unlockId = unlocks[index];
            if (string.IsNullOrWhiteSpace(unlockId))
                collector.Error("content.field.required", "Initial unlock IDs must be non-empty.", "setup", jsonPath: $"/initialUnlocks/{index}", parameterName: nameof(GameSetup.InitialUnlocks));
            else if (!seen.Add(unlockId))
                collector.Error("content.duplicate-id", $"Duplicate initial unlock ID '{unlockId}'.", "setup", jsonPath: $"/initialUnlocks/{index}", parameterName: nameof(GameSetup.InitialUnlocks));
        }
    }

    private static void ValidateServer(ServerDefinition server, string path, IssueCollector collector)
    {
        if (!server.Id.IsValid)
            collector.Error("content.field.invalid", "Server IDs must be non-empty and trimmed.", "network", path + "/id", parameterName: "server");
        if (string.IsNullOrWhiteSpace(server.Hostname) || server.Hostname != server.Hostname.Trim())
            collector.Error("content.field.invalid", "Server hostnames must be non-empty and trimmed.", "network", path + "/hostname", parameterName: "server");
        if (server.StartingMoney < 0 || server.MaximumMoney < 0 || server.StartingMoney > server.MaximumMoney)
            collector.Range("content.field.range", "Server money must be non-negative and no greater than its maximum.", "network", path + "/startingMoney", "server");
        if (!double.IsFinite(server.MinimumSecurity) || server.MinimumSecurity < 0 ||
            !double.IsFinite(server.StartingSecurity) || server.StartingSecurity < server.MinimumSecurity ||
            server.StartingSecurity > 100)
            collector.Range("content.field.range", "Server security must be finite, at least the minimum security and at most 100.", "network", path + "/startingSecurity", "server");
        if (!double.IsFinite(server.BaseDifficulty) || server.BaseDifficulty < 0)
            collector.Range("content.field.range", "Server base difficulty must be finite and non-negative.", "network", path + "/baseDifficulty", "server");
        if (server.RequiredHackingLevel < 1)
            collector.Range("content.field.range", "Required hacking level must be at least 1.", "network", path + "/requiredHackingLevel", "server");
        if (!double.IsFinite(server.GrowthParameter) || server.GrowthParameter < 0)
            collector.Range("content.field.range", "Growth parameter must be finite and non-negative.", "network", path + "/growthParameter", "server");
        if (!double.IsFinite(server.RamGb) || server.RamGb <= 0)
            collector.Range("content.field.range", "Server RAM must be finite and positive.", "network", path + "/ramGb", "server");
        if (server.RequiredPorts < 0)
            collector.Range("content.field.range", "Required ports cannot be negative.", "network", path + "/requiredPorts", "server");

        var supportedPorts = new HashSet<ServerPort>();
        if (!server.SupportedPorts.IsDefault)
        {
            for (var index = 0; index < server.SupportedPorts.Length; index++)
            {
                var port = server.SupportedPorts[index];
                if (!Enum.IsDefined(port))
                    collector.Error("content.field.invalid", $"Server '{server.Hostname}' has an unknown port.", "network", path + $"/ports/{index}", parameterName: "server");
                else if (!supportedPorts.Add(port))
                    collector.Error("content.duplicate-id", $"Server '{server.Hostname}' contains duplicate port '{port}'.", "network", path + $"/ports/{index}", parameterName: "server");
            }
        }
        if (server.RequiredPorts > supportedPorts.Count)
            collector.Range("content.field.range", "Required ports cannot exceed supported ports.", "network", path + "/requiredPorts", "server");
    }

    private static void ValidateContent(
        GameContent content,
        IReadOnlyCollection<string>? knownServerHostnames,
        IssueCollector collector)
    {
        collector.Content = content;
        ValidateNarrativeEntries(content, collector);
        ValidateDiscoveriesAndDialogues(content, knownServerHostnames, collector);
        ValidateFacilitiesAndCourses(content, collector);
        var companyIds = ValidateCompanies(content, collector);
        ValidateCrimes(content, collector);
        ValidateFactions(content, companyIds, knownServerHostnames, collector);
        ValidateAugmentations(content, collector);
        ValidateHardware(content, collector);
        ValidatePrograms(content, collector);
        ValidateUnlocksAndGuides(content, collector);
        ValidateRules(content, collector);
        ValidateDialogueConditionReferences(content, collector);
        ValidateRuleConditionReferences(content, collector);
    }

    private static void ValidateNarrativeEntries(GameContent content, IssueCollector collector)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (content.NarrativeEntries.IsDefault)
            return;
        for (var index = 0; index < content.NarrativeEntries.Length; index++)
        {
            var entry = content.NarrativeEntries[index];
            var path = $"/entries/{index}";
            if (entry is null)
            {
                collector.Error("content.null-entry", "Narrative entries cannot contain null values.", "narrative", jsonPath: path);
                continue;
            }
            if (string.IsNullOrWhiteSpace(entry.Id))
                collector.Error("content.field.required", "Narrative entry IDs must be non-empty.", "narrative", entry.Id, $"{path}/id");
            else if (!ids.Add(entry.Id))
                collector.Error("content.duplicate-id", $"Duplicate narrative entry ID '{entry.Id}'.", "narrative", entry.Id, $"{path}/id");
            if (entry.TextTemplate is null)
                collector.Error("content.field.required", $"Narrative entry '{entry.Id}' requires a text template.", "narrative", entry.Id, $"{path}/textTemplate");
        }
    }

    private static void ValidateDiscoveriesAndDialogues(
        GameContent content,
        IReadOnlyCollection<string>? knownServerHostnames,
        IssueCollector collector)
    {
        if (content.Discoveries.IsDefault)
            collector.Error("content.field.required", "Discoveries cannot be default.", "narrative", jsonPath: "/discoveries");
        if (content.Dialogues.IsDefault)
            collector.Error("content.field.required", "Dialogues cannot be default.", "narrative", jsonPath: "/dialogues");

        var knownHostnames = knownServerHostnames?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var discoveryIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var discoveryKeys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (!content.Discoveries.IsDefault)
        {
            for (var index = 0; index < content.Discoveries.Length; index++)
            {
                var discovery = content.Discoveries[index];
                var path = $"/discoveries/{index}";
                if (discovery is null)
                {
                    collector.Error("content.null-entry", "Discoveries cannot contain null values.", "narrative", jsonPath: path);
                    continue;
                }
                if (string.IsNullOrWhiteSpace(discovery.Id) || discovery.Id != discovery.Id.Trim())
                    collector.Error("content.field.invalid", "Discovery IDs must be non-empty and trimmed.", "narrative", discovery.Id, $"{path}/id");
                else if (!discoveryIds.Add(discovery.Id))
                    collector.Error("content.duplicate-id", $"Duplicate discovery ID '{discovery.Id}'.", "narrative", discovery.Id, $"{path}/id");
                if (discovery.TextTemplate is null)
                    collector.Error("content.field.required", $"Discovery '{discovery.Id}' requires a text template.", "narrative", discovery.Id, $"{path}/textTemplate");
                if (string.IsNullOrWhiteSpace(discovery.Hostname) || discovery.Hostname != discovery.Hostname.Trim())
                    collector.Error("content.field.invalid", $"Discovery '{discovery.Id}' requires a hostname.", "narrative", discovery.Id, $"{path}/hostname");
                else if (knownHostnames is not null && !knownHostnames.Contains(discovery.Hostname))
                    collector.Error("content.reference.missing", $"Discovery '{discovery.Id}' references unknown server '{discovery.Hostname}'.", "narrative", discovery.Id, $"{path}/hostname");
                if (string.IsNullOrWhiteSpace(discovery.Path) || discovery.Path != discovery.Path.Trim())
                    collector.Error("content.field.invalid", $"Discovery '{discovery.Id}' requires a path.", "narrative", discovery.Id, $"{path}/path");
                if (discovery.Classification is not null && discovery.Classification is not ("optional" or "required"))
                    collector.Error("content.field.invalid", $"Discovery '{discovery.Id}' has unknown classification '{discovery.Classification}'.", "narrative", discovery.Id, $"{path}/classification");

                if (!string.IsNullOrWhiteSpace(discovery.Hostname) && !string.IsNullOrWhiteSpace(discovery.Path))
                {
                    var key = $"{discovery.Hostname}|{discovery.Path}";
                    if (!discoveryKeys.TryAdd(key, index))
                    {
                        collector.Error(
                            "content.duplicate-id",
                            $"Duplicate discovery for '{discovery.Hostname}:{discovery.Path}'.",
                            "narrative",
                            discovery.Id,
                            $"{path}/hostname");
                    }
                }
            }
        }

        var dialogueIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (content.Dialogues.IsDefault)
            return;
        for (var index = 0; index < content.Dialogues.Length; index++)
        {
            var entry = content.Dialogues[index];
            var path = $"/dialogues/{index}";
            if (entry is null)
            {
                collector.Error("content.null-entry", "Dialogues cannot contain null values.", "narrative", jsonPath: path);
                continue;
            }
            var id = entry.Id;
            if (string.IsNullOrWhiteSpace(id) || id != id.Trim())
                collector.Error("content.field.invalid", "Dialogue entry IDs must be non-empty and trimmed.", "narrative", id, $"{path}/id");
            else if (!dialogueIds.Add(id))
                collector.Error("content.duplicate-id", $"Duplicate dialogue entry ID '{id}'.", "narrative", id, $"{path}/id");
            if (!Enum.IsDefined(entry.Kind))
                collector.Error("content.field.invalid", $"Dialogue entry '{id}' has an unknown kind.", "narrative", id, $"{path}/kind");
            if (string.IsNullOrWhiteSpace(entry.Act))
                collector.Error("content.field.required", $"Dialogue entry '{id}' requires an act.", "narrative", id, $"{path}/act");
            if (string.IsNullOrWhiteSpace(entry.Category))
                collector.Error("content.field.required", $"Dialogue entry '{id}' requires a category.", "narrative", id, $"{path}/category");
            if (string.IsNullOrWhiteSpace(entry.Title))
                collector.Error("content.field.required", $"Dialogue entry '{id}' requires a title.", "narrative", id, $"{path}/title");
            if (string.IsNullOrWhiteSpace(entry.RootNodeId) || entry.RootNodeId != entry.RootNodeId.Trim())
                collector.Error("content.field.invalid", $"Dialogue entry '{id}' requires a root node ID.", "narrative", id, $"{path}/rootNodeId");
            if (entry.Nodes.IsDefaultOrEmpty)
            {
                collector.Error("content.field.required", $"Dialogue entry '{id}' requires at least one node.", "narrative", id, $"{path}/nodes");
                continue;
            }

            if (entry.Kind == DialogueEntryKind.Scene)
            {
                if (string.IsNullOrWhiteSpace(entry.PendingNotice))
                    collector.Error("content.field.required", $"Dialogue scene '{id}' requires a pending notice.", "narrative", id, $"{path}/pendingNotice");
            }
            else if (entry.PendingNotice is not null)
            {
                collector.Error("content.field.invalid", $"Dialogue topic '{id}' cannot define a pending notice.", "narrative", id, $"{path}/pendingNotice");
            }

            if (entry.Requirements is not null)
                ValidateConditionShape(entry.Requirements, "narrative", id, $"{path}/requirements", ConditionContext.Dialogue, $"Dialogue entry '{id}' requirements", collector);

            var nodeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var repliesByNode = new List<(string NodeId, string Path, ImmutableArray<DialogueReplyDefinition> Replies)>();
            var additionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var nodeIndex = 0; nodeIndex < entry.Nodes.Length; nodeIndex++)
            {
                var node = entry.Nodes[nodeIndex];
                var nodePath = $"{path}/nodes/{nodeIndex}";
                if (node is null)
                {
                    collector.Error("content.null-entry", $"Dialogue entry '{id}' contains a null node.", "narrative", id, nodePath);
                    continue;
                }
                if (string.IsNullOrWhiteSpace(node.Id) || node.Id != node.Id.Trim())
                    collector.Error("content.field.invalid", $"Dialogue entry '{id}' node IDs must be non-empty and trimmed.", "narrative", id, $"{nodePath}/id");
                else if (!nodeIds.Add(node.Id))
                    collector.Error("content.duplicate-id", $"Dialogue entry '{id}' contains duplicate node ID '{node.Id}'.", "narrative", id, $"{nodePath}/id");
                if (node.Text is null)
                    collector.Error("content.field.required", $"Dialogue entry '{id}' node '{node.Id}' requires text.", "narrative", id, $"{nodePath}/text");
                if (node.Replies.IsDefault)
                    collector.Error("content.field.required", $"Dialogue entry '{id}' node '{node.Id}' requires a replies collection.", "narrative", id, $"{nodePath}/replies");
                if (!node.Additions.IsDefault)
                {
                    for (var additionIndex = 0; additionIndex < node.Additions.Length; additionIndex++)
                    {
                        var addition = node.Additions[additionIndex];
                        var additionPath = $"{nodePath}/additions/{additionIndex}";
                        if (addition is null)
                        {
                            collector.Error("content.null-entry", $"Dialogue entry '{id}' node '{node.Id}' contains a null addition.", "narrative", id, additionPath);
                            continue;
                        }
                        if (string.IsNullOrWhiteSpace(addition.Id) || addition.Id != addition.Id.Trim())
                            collector.Error("content.field.invalid", $"Dialogue entry '{id}' node '{node.Id}' addition IDs must be non-empty and trimmed.", "narrative", id, $"{additionPath}/id");
                        else if (!additionIds.Add(addition.Id))
                            collector.Error("content.duplicate-id", $"Dialogue entry '{id}' contains duplicate addition ID '{addition.Id}'.", "narrative", id, $"{additionPath}/id");
                        if (string.IsNullOrWhiteSpace(addition.Text))
                            collector.Error("content.field.required", $"Dialogue entry '{id}' node '{node.Id}' addition '{addition.Id}' requires text.", "narrative", id, $"{additionPath}/text");
                        if (addition.Condition is null)
                            collector.Error("content.field.required", $"Dialogue entry '{id}' node '{node.Id}' addition '{addition.Id}' requires a condition.", "narrative", id, $"{additionPath}/condition");
                        else
                        {
                            ValidateConditionShape(
                                addition.Condition,
                                "narrative",
                                id,
                                $"{additionPath}/condition",
                                ConditionContext.Dialogue,
                                $"Dialogue entry '{id}' addition '{addition.Id}'",
                                collector);
                        }
                    }
                }
                if (!node.Replies.IsDefault)
                    repliesByNode.Add((node.Id ?? string.Empty, nodePath, node.Replies));
            }

            if (!string.IsNullOrWhiteSpace(entry.RootNodeId) && !nodeIds.Contains(entry.RootNodeId))
                collector.Error("content.reference.missing", $"Dialogue entry '{id}' references missing root node '{entry.RootNodeId}'.", "narrative", id, $"{path}/rootNodeId");

            var allReplyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (nodeId, nodePath, replies) in repliesByNode)
            {
                var replyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (var replyIndex = 0; replyIndex < replies.Length; replyIndex++)
                {
                    var reply = replies[replyIndex];
                    var replyPath = $"{nodePath}/replies/{replyIndex}";
                    if (reply is null)
                    {
                        collector.Error("content.null-entry", $"Dialogue node '{nodeId}' contains a null reply.", "narrative", id, replyPath);
                        continue;
                    }
                    if (string.IsNullOrWhiteSpace(reply.Id) || reply.Id != reply.Id.Trim())
                        collector.Error("content.field.invalid", $"Dialogue node '{nodeId}' reply IDs must be non-empty and trimmed.", "narrative", id, $"{replyPath}/id");
                    else
                    {
                        if (!replyIds.Add(reply.Id))
                            collector.Error("content.duplicate-id", $"Dialogue node '{nodeId}' contains duplicate reply ID '{reply.Id}'.", "narrative", id, $"{replyPath}/id");
                        if (!allReplyIds.Add(reply.Id))
                            collector.Error("content.duplicate-id", $"Dialogue entry '{id}' contains duplicate reply ID '{reply.Id}'.", "narrative", id, $"{replyPath}/id");
                    }
                    if (string.IsNullOrWhiteSpace(reply.Text))
                        collector.Error("content.field.required", $"Dialogue node '{nodeId}' reply '{reply.Id}' requires text.", "narrative", id, $"{replyPath}/text");
                    if (reply.NextNodeId is not null)
                    {
                        if (string.IsNullOrWhiteSpace(reply.NextNodeId) || reply.NextNodeId != reply.NextNodeId.Trim())
                            collector.Error("content.field.invalid", $"Dialogue node '{nodeId}' reply '{reply.Id}' has an invalid next node ID.", "narrative", id, $"{replyPath}/nextNodeId");
                        else if (!nodeIds.Contains(reply.NextNodeId))
                            collector.Error("content.reference.missing", $"Dialogue node '{nodeId}' reply '{reply.Id}' references unknown node '{reply.NextNodeId}'.", "narrative", id, $"{replyPath}/nextNodeId");
                    }
                }
            }
        }
    }

    private static void ValidateFacilitiesAndCourses(GameContent content, IssueCollector collector)
    {
        var facilityKinds = new Dictionary<string, FacilityKind>(StringComparer.OrdinalIgnoreCase);
        if (!content.Facilities.IsDefault)
        {
            for (var index = 0; index < content.Facilities.Length; index++)
            {
                var facility = content.Facilities[index];
                var path = $"/facilities/{index}";
                if (facility is null)
                {
                    collector.Error("content.null-entry", "Facilities cannot contain null values.", "activities", jsonPath: path);
                    continue;
                }
                if (string.IsNullOrWhiteSpace(facility.Id) || facility.Id != facility.Id.Trim())
                    collector.Error("content.field.invalid", "Facility IDs must be non-empty and trimmed.", "activities", facility.Id, $"{path}/id");
                else if (!facilityKinds.TryAdd(facility.Id, facility.Kind))
                    collector.Error("content.duplicate-id", $"Duplicate facility ID '{facility.Id}'.", "activities", facility.Id, $"{path}/id");
                if (!Enum.IsDefined(facility.Kind))
                    collector.Error("content.field.invalid", $"Facility '{facility.Id}' has an unknown kind.", "activities", facility.Id, $"{path}/kind");
                if (string.IsNullOrWhiteSpace(facility.Name))
                    collector.Error("content.field.required", $"Facility '{facility.Id}' requires a name.", "activities", facility.Id, $"{path}/name");
                if (!double.IsFinite(facility.ExperienceMultiplier) || facility.ExperienceMultiplier <= 0d)
                    collector.Range("content.field.range", $"Facility '{facility.Id}' experience multiplier must be finite and positive.", "activities", $"{path}/experienceMultiplier", nameof(content.Facilities));
                if (facility.CostMultiplier <= 0m)
                    collector.Range("content.field.range", $"Facility '{facility.Id}' cost multiplier must be positive.", "activities", $"{path}/costMultiplier", nameof(content.Facilities));
            }
        }

        var courseIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (content.Courses.IsDefault)
            return;
        for (var index = 0; index < content.Courses.Length; index++)
        {
            var course = content.Courses[index];
            var path = $"/courses/{index}";
            if (course is null)
            {
                collector.Error("content.null-entry", "Courses cannot contain null values.", "activities", jsonPath: path);
                continue;
            }
            if (string.IsNullOrWhiteSpace(course.Id) || course.Id != course.Id.Trim())
                collector.Error("content.field.invalid", "Course IDs must be non-empty and trimmed.", "activities", course.Id, $"{path}/id");
            else if (!courseIds.Add(course.Id))
                collector.Error("content.duplicate-id", $"Duplicate course ID '{course.Id}'.", "activities", course.Id, $"{path}/id");
            if (!Enum.IsDefined(course.Kind))
                collector.Error("content.field.invalid", $"Course '{course.Id}' has an unknown kind.", "activities", course.Id, $"{path}/kind");
            if (string.IsNullOrWhiteSpace(course.Name))
                collector.Error("content.field.required", $"Course '{course.Id}' requires a name.", "activities", course.Id, $"{path}/name");
            if (course.CostPerSecond < 0m)
                collector.Range("content.field.range", $"Course '{course.Id}' cost per second cannot be negative.", "activities", $"{path}/costPerSecond", nameof(content.Courses));
            ValidateSkillRates(course.ExperiencePerSecond, "activities", course.Id, $"{path}/experiencePerSecond", $"Course '{course.Id}'", nameof(content.Courses), collector);

            if (course.AllowedFacilityIds.IsDefault)
                continue;
            var allowedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var facilityIndex = 0; facilityIndex < course.AllowedFacilityIds.Length; facilityIndex++)
            {
                var facilityId = course.AllowedFacilityIds[facilityIndex];
                var facilityPath = $"{path}/allowedFacilityIds/{facilityIndex}";
                if (string.IsNullOrWhiteSpace(facilityId))
                    collector.Error("content.field.required", $"Course '{course.Id}' contains an empty allowed facility ID.", "activities", course.Id, facilityPath);
                else if (!allowedIds.Add(facilityId))
                    collector.Error("content.duplicate-id", $"Course '{course.Id}' contains duplicate allowed facility ID '{facilityId}'.", "activities", course.Id, facilityPath);
                else if (!facilityKinds.TryGetValue(facilityId, out var facilityKind))
                    collector.Error("content.reference.missing", $"Course '{course.Id}' references unknown facility '{facilityId}'.", "activities", course.Id, facilityPath);
                else if (facilityKind != course.Kind)
                    collector.Error("content.reference.incompatible", $"Course '{course.Id}' kind '{course.Kind}' does not match facility '{facilityId}' kind '{facilityKind}'.", "activities", course.Id, facilityPath);
            }
        }
    }

    private static HashSet<string> ValidateCompanies(GameContent content, IssueCollector collector)
    {
        var companyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (content.Companies.IsDefault)
            return companyIds;
        for (var companyIndex = 0; companyIndex < content.Companies.Length; companyIndex++)
        {
            var company = content.Companies[companyIndex];
            var path = $"/companies/{companyIndex}";
            if (company is null)
            {
                collector.Error("content.null-entry", "Companies cannot contain null values.", "activities", jsonPath: path);
                continue;
            }
            if (string.IsNullOrWhiteSpace(company.Id) || company.Id != company.Id.Trim())
                collector.Error("content.field.invalid", "Company IDs must be non-empty and trimmed.", "activities", company.Id, $"{path}/id");
            else if (!companyIds.Add(company.Id))
                collector.Error("content.duplicate-id", $"Duplicate company ID '{company.Id}'.", "activities", company.Id, $"{path}/id");
            if (string.IsNullOrWhiteSpace(company.Name))
                collector.Error("content.field.required", $"Company '{company.Id}' requires a name.", "activities", company.Id, $"{path}/name");
            if (company.Careers.IsDefaultOrEmpty)
            {
                collector.Error("content.field.required", $"Company '{company.Id}' requires at least one career.", "activities", company.Id, $"{path}/careers");
                continue;
            }

            var careerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rankIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var careerIndex = 0; careerIndex < company.Careers.Length; careerIndex++)
            {
                var career = company.Careers[careerIndex];
                var careerPath = $"{path}/careers/{careerIndex}";
                if (career is null)
                {
                    collector.Error("content.null-entry", $"Company '{company.Id}' contains a null career.", "activities", company.Id, careerPath);
                    continue;
                }
                if (string.IsNullOrWhiteSpace(career.Id) || career.Id != career.Id.Trim())
                    collector.Error("content.field.invalid", $"Company '{company.Id}' career IDs must be non-empty and trimmed.", "activities", company.Id, $"{careerPath}/id");
                else if (!careerIds.Add(career.Id))
                    collector.Error("content.duplicate-id", $"Company '{company.Id}' contains duplicate career ID '{career.Id}'.", "activities", company.Id, $"{careerPath}/id");
                if (string.IsNullOrWhiteSpace(career.Name))
                    collector.Error("content.field.required", $"Company '{company.Id}' career '{career.Id}' requires a name.", "activities", company.Id, $"{careerPath}/name");
                if (career.Ranks.IsDefaultOrEmpty)
                {
                    collector.Error("content.field.required", $"Company '{company.Id}' career '{career.Id}' requires at least one rank.", "activities", company.Id, $"{careerPath}/ranks");
                    continue;
                }

                for (var rankIndex = 0; rankIndex < career.Ranks.Length; rankIndex++)
                {
                    var rank = career.Ranks[rankIndex];
                    var rankPath = $"{careerPath}/ranks/{rankIndex}";
                    if (rank is null)
                    {
                        collector.Error("content.null-entry", $"Company '{company.Id}' career '{career.Id}' contains a null rank.", "activities", company.Id, rankPath);
                        continue;
                    }
                    if (string.IsNullOrWhiteSpace(rank.Id) || rank.Id != rank.Id.Trim())
                        collector.Error("content.field.invalid", $"Company '{company.Id}' rank IDs must be non-empty and trimmed.", "activities", company.Id, $"{rankPath}/id");
                    else if (!rankIds.Add(rank.Id))
                        collector.Error("content.duplicate-id", $"Company '{company.Id}' contains duplicate rank ID '{rank.Id}'.", "activities", company.Id, $"{rankPath}/id");
                    if (string.IsNullOrWhiteSpace(rank.Name))
                        collector.Error("content.field.required", $"Company '{company.Id}' rank '{rank.Id}' requires a name.", "activities", company.Id, $"{rankPath}/name");
                    if (rank.SalaryPerSecond < 0m)
                        collector.Range("content.field.range", $"Company '{company.Id}' rank '{rank.Id}' salary cannot be negative.", "activities", $"{rankPath}/salaryPerSecond", nameof(content.Companies));
                    if (!double.IsFinite(rank.ReputationPerSecond) || rank.ReputationPerSecond < 0d)
                        collector.Range("content.field.range", $"Company '{company.Id}' rank '{rank.Id}' reputation rate must be finite and non-negative.", "activities", $"{rankPath}/reputationPerSecond", nameof(content.Companies));
                    if (!double.IsFinite(rank.ReputationSkillFloor) || rank.ReputationSkillFloor < 0d)
                        collector.Range("content.field.range", $"Company '{company.Id}' rank '{rank.Id}' reputation skill floor must be finite and non-negative.", "activities", $"{rankPath}/reputationSkillFloor", nameof(content.Companies));
                    if (!double.IsFinite(rank.RequiredCompanyReputation) || rank.RequiredCompanyReputation < 0d)
                        collector.Range("content.field.range", $"Company '{company.Id}' rank '{rank.Id}' required company reputation must be finite and non-negative.", "activities", $"{rankPath}/requiredCompanyReputation", nameof(content.Companies));
                    ValidateSkillRates(rank.ExperiencePerSecond, "activities", company.Id, $"{rankPath}/experiencePerSecond", $"Company '{company.Id}' rank '{rank.Id}'", nameof(content.Companies), collector);
                    ValidateSkillWeights(rank.ReputationWeights, "activities", company.Id, $"{rankPath}/reputationWeights", $"Company '{company.Id}' rank '{rank.Id}' reputation weights", nameof(content.Companies), collector);
                    ValidateSkillMap(rank.RequiredSkills, "activities", company.Id, $"{rankPath}/requiredSkills", $"Company '{company.Id}' rank '{rank.Id}'", nameof(content.Companies), collector);
                }
            }
        }
        return companyIds;
    }

    private static void ValidateCrimes(GameContent content, IssueCollector collector)
    {
        if (content.Crimes.IsDefault)
            return;
        var crimeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < content.Crimes.Length; index++)
        {
            var crime = content.Crimes[index];
            var path = $"/crimes/{index}";
            if (crime is null)
            {
                collector.Error("content.null-entry", "Crimes cannot contain null values.", "activities", jsonPath: path);
                continue;
            }
            if (string.IsNullOrWhiteSpace(crime.Id) || crime.Id != crime.Id.Trim())
                collector.Error("content.field.invalid", "Crime IDs must be non-empty and trimmed.", "activities", crime.Id, $"{path}/id");
            else if (!crimeIds.Add(crime.Id))
                collector.Error("content.duplicate-id", $"Duplicate crime ID '{crime.Id}'.", "activities", crime.Id, $"{path}/id");
            if (string.IsNullOrWhiteSpace(crime.Name))
                collector.Error("content.field.required", $"Crime '{crime.Id}' requires a name.", "activities", crime.Id, $"{path}/name");
            if (crime.Duration <= TimeSpan.Zero)
                collector.Range("content.field.range", $"Crime '{crime.Id}' duration must be positive.", "activities", $"{path}/durationSeconds", nameof(content.Crimes));
            if (crime.MoneyReward < 0m)
                collector.Range("content.field.range", $"Crime '{crime.Id}' money reward cannot be negative.", "activities", $"{path}/money", nameof(content.Crimes));
            if (!double.IsFinite(crime.Difficulty) || crime.Difficulty <= 0d)
                collector.Range("content.field.range", $"Crime '{crime.Id}' difficulty must be finite and positive.", "activities", $"{path}/difficulty", nameof(content.Crimes));
            ValidateSkillRates(crime.Experience, "activities", crime.Id, $"{path}/experience", $"Crime '{crime.Id}' experience", nameof(content.Crimes), collector);
            ValidateSkillWeights(crime.SuccessWeights, "activities", crime.Id, $"{path}/successWeights", $"Crime '{crime.Id}' success weights", nameof(content.Crimes), collector);
        }
    }

    private static void ValidateFactions(
        GameContent content,
        HashSet<string> companyIds,
        IReadOnlyCollection<string>? knownServerHostnames,
        IssueCollector collector)
    {
        var factionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (content.Factions.IsDefault)
            return;
        for (var index = 0; index < content.Factions.Length; index++)
        {
            var faction = content.Factions[index];
            var path = $"/factions/{index}";
            if (faction is null)
            {
                collector.Error("content.null-entry", "Factions cannot contain null values.", "factions", jsonPath: path);
                continue;
            }
            if (string.IsNullOrWhiteSpace(faction.Id) || faction.Id != faction.Id.Trim())
                collector.Error("content.field.invalid", "Faction IDs must be non-empty and trimmed.", "factions", faction.Id, $"{path}/id");
            else if (!factionIds.Add(faction.Id))
                collector.Error("content.duplicate-id", $"Duplicate faction ID '{faction.Id}'.", "factions", faction.Id, $"{path}/id");
            if (string.IsNullOrWhiteSpace(faction.Name))
                collector.Error("content.field.required", $"Faction '{faction.Id}' requires a name.", "factions", faction.Id, $"{path}/name");
            if (string.IsNullOrWhiteSpace(faction.Description))
                collector.Error("content.field.required", $"Faction '{faction.Id}' requires a description.", "factions", faction.Id, $"{path}/description");
            if (faction.Requirements is null)
                collector.Error("content.field.required", $"Faction '{faction.Id}' requires requirements.", "factions", faction.Id, $"{path}/requirements");
            else
            {
                ValidateRequirements(
                    faction.Requirements,
                    "factions",
                    faction.Id,
                    $"{path}/requirements",
                    $"Faction '{faction.Id}'",
                    companyIds,
                    knownServerHostnames,
                    nameof(content.Factions),
                    collector);
            }
            if (faction.WorkKinds.IsDefaultOrEmpty)
                collector.Error("content.field.required", $"Faction '{faction.Id}' requires at least one work kind.", "factions", faction.Id, $"{path}/workKinds");
            else
            {
                var workKinds = new HashSet<FactionWorkKind>();
                for (var workIndex = 0; workIndex < faction.WorkKinds.Length; workIndex++)
                {
                    var workKind = faction.WorkKinds[workIndex];
                    if (!Enum.IsDefined(workKind))
                        collector.Error("content.field.invalid", $"Faction '{faction.Id}' has an unknown work kind.", "factions", faction.Id, $"{path}/workKinds/{workIndex}");
                    else if (!workKinds.Add(workKind))
                        collector.Error("content.duplicate-id", $"Faction '{faction.Id}' contains duplicate work kind '{workKind}'.", "factions", faction.Id, $"{path}/workKinds/{workIndex}");
                }
            }
        }

        for (var index = 0; index < content.Factions.Length; index++)
        {
            var faction = content.Factions[index];
            if (faction is null)
                continue;
            var path = $"/factions/{index}/enemies";
            if (faction.Enemies.IsDefault)
                continue;
            var enemies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var enemyIndex = 0; enemyIndex < faction.Enemies.Length; enemyIndex++)
            {
                var enemyId = faction.Enemies[enemyIndex];
                var enemyPath = $"{path}/{enemyIndex}";
                if (string.IsNullOrWhiteSpace(enemyId))
                    collector.Error("content.field.required", $"Faction '{faction.Id}' contains an empty enemy ID.", "factions", faction.Id, enemyPath);
                else if (string.Equals(enemyId, faction.Id, StringComparison.OrdinalIgnoreCase))
                    collector.Error("content.field.invalid", $"Faction '{faction.Id}' cannot be its own enemy.", "factions", faction.Id, enemyPath);
                else if (!enemies.Add(enemyId))
                    collector.Error("content.duplicate-id", $"Faction '{faction.Id}' contains duplicate enemy '{enemyId}'.", "factions", faction.Id, enemyPath);
                else if (!factionIds.Contains(enemyId))
                    collector.Error("content.reference.missing", $"Faction '{faction.Id}' references unknown enemy '{enemyId}'.", "factions", faction.Id, enemyPath);
            }
        }
    }

    private static void ValidateAugmentations(GameContent content, IssueCollector collector)
    {
        var augmentationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var factionIds = content.Factions
            .Where(faction => faction is not null && !string.IsNullOrWhiteSpace(faction.Id))
            .Select(faction => faction.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (content.Augmentations.IsDefault)
            return;
        for (var index = 0; index < content.Augmentations.Length; index++)
        {
            var augmentation = content.Augmentations[index];
            var path = $"/augmentations/{index}";
            if (augmentation is null)
            {
                collector.Error("content.null-entry", "Augmentations cannot contain null values.", "augmentations", jsonPath: path);
                continue;
            }
            if (string.IsNullOrWhiteSpace(augmentation.Id) || augmentation.Id != augmentation.Id.Trim())
                collector.Error("content.field.invalid", "Augmentation IDs must be non-empty and trimmed.", "augmentations", augmentation.Id, $"{path}/id");
            else if (!augmentationIds.Add(augmentation.Id))
                collector.Error("content.duplicate-id", $"Duplicate augmentation ID '{augmentation.Id}'.", "augmentations", augmentation.Id, $"{path}/id");
            if (string.IsNullOrWhiteSpace(augmentation.Name))
                collector.Error("content.field.required", $"Augmentation '{augmentation.Id}' requires a name.", "augmentations", augmentation.Id, $"{path}/name");
            if (string.IsNullOrWhiteSpace(augmentation.Description))
                collector.Error("content.field.required", $"Augmentation '{augmentation.Id}' requires a description.", "augmentations", augmentation.Id, $"{path}/description");
            if (augmentation.BasePrice < 0m)
                collector.Range("content.field.range", $"Augmentation '{augmentation.Id}' price cannot be negative.", "augmentations", $"{path}/basePrice", nameof(content.Augmentations));
            if (!double.IsFinite(augmentation.BaseReputation) || augmentation.BaseReputation < 0d)
                collector.Range("content.field.range", $"Augmentation '{augmentation.Id}' reputation requirement must be finite and non-negative.", "augmentations", $"{path}/baseReputation", nameof(content.Augmentations));
            if (augmentation.Effects is null || augmentation.Effects.IsEmpty)
            {
                collector.Error("content.field.required", $"Augmentation '{augmentation.Id}' requires at least one effect.", "augmentations", augmentation.Id, $"{path}/effects");
            }
            else
            {
                foreach (var effect in augmentation.Effects)
                {
                    if (!Enum.IsDefined(effect.Key))
                        collector.Error("content.field.invalid", $"Augmentation '{augmentation.Id}' has an unknown effect.", "augmentations", augmentation.Id, $"{path}/effects");
                    else if (!double.IsFinite(effect.Value) || effect.Value <= 0d)
                        collector.Range("content.field.range", $"Augmentation '{augmentation.Id}' effect '{effect.Key}' must be finite and positive.", "augmentations", $"{path}/effects/{effect.Key}", nameof(content.Augmentations));
                }
            }

            var sellers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!augmentation.SellerFactionIds.IsDefault)
            {
                for (var sellerIndex = 0; sellerIndex < augmentation.SellerFactionIds.Length; sellerIndex++)
                {
                    var factionId = augmentation.SellerFactionIds[sellerIndex];
                    var sellerPath = $"{path}/sellerFactionIds/{sellerIndex}";
                    if (string.IsNullOrWhiteSpace(factionId))
                        collector.Error("content.field.required", $"Augmentation '{augmentation.Id}' contains an empty seller faction ID.", "augmentations", augmentation.Id, sellerPath);
                    else if (!sellers.Add(factionId))
                        collector.Error("content.duplicate-id", $"Augmentation '{augmentation.Id}' contains duplicate seller '{factionId}'.", "augmentations", augmentation.Id, sellerPath);
                    else if (!factionIds.Contains(factionId))
                        collector.Error("content.reference.missing", $"Augmentation '{augmentation.Id}' references unknown seller '{factionId}'.", "augmentations", augmentation.Id, sellerPath);
                }
            }
            if (!augmentation.Repeatable && sellers.Count == 0)
                collector.Error("content.field.required", $"Augmentation '{augmentation.Id}' requires at least one seller faction.", "augmentations", augmentation.Id, $"{path}/sellerFactionIds");
        }

        for (var index = 0; index < content.Augmentations.Length; index++)
        {
            var augmentation = content.Augmentations[index];
            if (augmentation is null || augmentation.Prerequisites.IsDefault)
                continue;
            var prerequisites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var prerequisiteIndex = 0; prerequisiteIndex < augmentation.Prerequisites.Length; prerequisiteIndex++)
            {
                var prerequisiteId = augmentation.Prerequisites[prerequisiteIndex];
                var prerequisitePath = $"/augmentations/{index}/prerequisites/{prerequisiteIndex}";
                if (string.IsNullOrWhiteSpace(prerequisiteId))
                    collector.Error("content.field.required", $"Augmentation '{augmentation.Id}' contains an empty prerequisite ID.", "augmentations", augmentation.Id, prerequisitePath);
                else if (string.Equals(prerequisiteId, augmentation.Id, StringComparison.OrdinalIgnoreCase))
                    collector.Error("content.field.invalid", $"Augmentation '{augmentation.Id}' cannot require itself.", "augmentations", augmentation.Id, prerequisitePath);
                else if (!prerequisites.Add(prerequisiteId))
                    collector.Error("content.duplicate-id", $"Augmentation '{augmentation.Id}' contains duplicate prerequisite '{prerequisiteId}'.", "augmentations", augmentation.Id, prerequisitePath);
                else if (!augmentationIds.Contains(prerequisiteId))
                    collector.Error("content.reference.missing", $"Augmentation '{augmentation.Id}' references unknown prerequisite '{prerequisiteId}'.", "augmentations", augmentation.Id, prerequisitePath);
            }
        }
    }

    private static void ValidateHardware(GameContent content, IssueCollector collector)
    {
        var hardwareIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unlockIds = content.Unlocks
            .Where(unlock => unlock is not null && !string.IsNullOrWhiteSpace(unlock.Id))
            .Select(unlock => unlock.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (content.Hardware.IsDefault)
            return;
        for (var index = 0; index < content.Hardware.Length; index++)
        {
            var hardware = content.Hardware[index];
            var path = $"/hardware/{index}";
            if (hardware is null)
            {
                collector.Error("content.null-entry", "Hardware cannot contain null values.", "hardware", jsonPath: path);
                continue;
            }
            if (string.IsNullOrWhiteSpace(hardware.Id) || hardware.Id != hardware.Id.Trim())
                collector.Error("content.field.invalid", "Hardware IDs must be non-empty and trimmed.", "hardware", hardware.Id, $"{path}/id");
            else if (!hardwareIds.Add(hardware.Id))
                collector.Error("content.duplicate-id", $"Duplicate hardware ID '{hardware.Id}'.", "hardware", hardware.Id, $"{path}/id");
            if (string.IsNullOrWhiteSpace(hardware.Name))
                collector.Error("content.field.required", $"Hardware '{hardware.Id}' requires a name.", "hardware", hardware.Id, $"{path}/name");
            if (string.IsNullOrWhiteSpace(hardware.Description))
                collector.Error("content.field.required", $"Hardware '{hardware.Id}' requires a description.", "hardware", hardware.Id, $"{path}/description");
            if (hardware.Price < 0m)
                collector.Range("content.field.range", $"Hardware '{hardware.Id}' price cannot be negative.", "hardware", $"{path}/price", nameof(content.Hardware));
            if (!Enum.IsDefined(hardware.OwnershipScope))
                collector.Error("content.field.invalid", $"Hardware '{hardware.Id}' has an unknown ownership scope.", "hardware", hardware.Id, $"{path}/ownershipScope");
            if (hardware.Effects.IsDefaultOrEmpty)
            {
                collector.Error("content.field.required", $"Hardware '{hardware.Id}' requires at least one effect.", "hardware", hardware.Id, $"{path}/effects");
                continue;
            }
            for (var effectIndex = 0; effectIndex < hardware.Effects.Length; effectIndex++)
            {
                var effect = hardware.Effects[effectIndex];
                var effectPath = $"{path}/effects/{effectIndex}";
                switch (effect)
                {
                    case null:
                        collector.Error("content.null-entry", $"Hardware '{hardware.Id}' contains a null effect.", "hardware", hardware.Id, effectPath);
                        break;
                    case UnlockPresentationEffect unlockPresentation:
                        if (string.IsNullOrWhiteSpace(unlockPresentation.FeatureId))
                            collector.Error("content.field.required", $"Hardware '{hardware.Id}' requires a non-empty presentation feature ID.", "hardware", hardware.Id, $"{effectPath}/featureId");
                        break;
                    case GrantGameplayUnlockEffect grantUnlock:
                        if (string.IsNullOrWhiteSpace(grantUnlock.UnlockId))
                            collector.Error("content.field.required", $"Hardware '{hardware.Id}' requires a non-empty gameplay unlock ID.", "hardware", hardware.Id, $"{effectPath}/unlockId");
                        else if (!unlockIds.Contains(grantUnlock.UnlockId))
                            collector.Error("content.reference.missing", $"Hardware '{hardware.Id}' effect 'grantGameplayUnlock' references unknown unlock '{grantUnlock.UnlockId}'.", "hardware", hardware.Id, $"{effectPath}/unlockId");
                        break;
                    default:
                        collector.Error("content.field.invalid", $"Hardware '{hardware.Id}' has an unsupported effect type.", "hardware", hardware.Id, effectPath);
                        break;
                }
            }
        }

        for (var index = 0; index < content.Hardware.Length; index++)
        {
            var hardware = content.Hardware[index];
            if (hardware is null || hardware.Prerequisites.IsDefault)
                continue;
            var prerequisites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var prerequisiteIndex = 0; prerequisiteIndex < hardware.Prerequisites.Length; prerequisiteIndex++)
            {
                var prerequisiteId = hardware.Prerequisites[prerequisiteIndex];
                var prerequisitePath = $"/hardware/{index}/prerequisites/{prerequisiteIndex}";
                if (string.IsNullOrWhiteSpace(prerequisiteId))
                    collector.Error("content.field.required", $"Hardware '{hardware.Id}' contains an empty prerequisite ID.", "hardware", hardware.Id, prerequisitePath);
                else if (string.Equals(prerequisiteId, hardware.Id, StringComparison.OrdinalIgnoreCase))
                    collector.Error("content.field.invalid", $"Hardware '{hardware.Id}' cannot require itself.", "hardware", hardware.Id, prerequisitePath);
                else if (!prerequisites.Add(prerequisiteId))
                    collector.Error("content.duplicate-id", $"Hardware '{hardware.Id}' contains duplicate prerequisite '{prerequisiteId}'.", "hardware", hardware.Id, prerequisitePath);
                else if (!hardwareIds.Contains(prerequisiteId))
                    collector.Error("content.reference.missing", $"Hardware '{hardware.Id}' references unknown prerequisite '{prerequisiteId}'.", "hardware", hardware.Id, prerequisitePath);
            }
        }
    }

    private static void ValidatePrograms(GameContent content, IssueCollector collector)
    {
        var unlockIds = content.Unlocks
            .Where(unlock => unlock is not null && !string.IsNullOrWhiteSpace(unlock.Id))
            .Select(unlock => unlock.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (content.Programs.IsDefault)
            return;
        var programIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < content.Programs.Length; index++)
        {
            var program = content.Programs[index];
            var path = $"/programs/{index}";
            if (program is null)
            {
                collector.Error("content.null-entry", "Programs cannot contain null values.", "programs", jsonPath: path);
                continue;
            }
            if (string.IsNullOrWhiteSpace(program.Id) || program.Id != program.Id.Trim())
                collector.Error("content.field.invalid", "Program IDs must be non-empty and trimmed.", "programs", program.Id, $"{path}/id");
            else if (!programIds.Add(program.Id))
                collector.Error("content.duplicate-id", $"Duplicate program ID '{program.Id}'.", "programs", program.Id, $"{path}/id");
            if (string.IsNullOrWhiteSpace(program.Name))
                collector.Error("content.field.required", $"Program '{program.Id}' requires a name.", "programs", program.Id, $"{path}/name");
            if (string.IsNullOrWhiteSpace(program.Description))
                collector.Error("content.field.required", $"Program '{program.Id}' requires a description.", "programs", program.Id, $"{path}/description");
            if (string.IsNullOrWhiteSpace(program.Tagline))
                collector.Error("content.field.required", $"Program '{program.Id}' requires a tagline.", "programs", program.Id, $"{path}/tagline");
            if (!Enum.IsDefined(program.Category))
                collector.Error("content.field.invalid", $"Program '{program.Id}' has an unknown category.", "programs", program.Id, $"{path}/category");
            if (program.Price < 0m)
                collector.Range("content.field.range", $"Program '{program.Id}' price cannot be negative.", "programs", $"{path}/price", nameof(content.Programs));
            if (program.Effects.IsDefaultOrEmpty)
            {
                collector.Error("content.field.required", $"Program '{program.Id}' requires at least one effect.", "programs", program.Id, $"{path}/effects");
                continue;
            }

            var openedPorts = new HashSet<ServerPort>();
            var grantedUnlocks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var effectIndex = 0; effectIndex < program.Effects.Length; effectIndex++)
            {
                var effect = program.Effects[effectIndex];
                var effectPath = $"{path}/effects/{effectIndex}";
                switch (effect)
                {
                    case null:
                        collector.Error("content.null-entry", $"Program '{program.Id}' contains a null effect.", "programs", program.Id, effectPath);
                        break;
                    case OpenServerPortEffect openPort:
                        if (!Enum.IsDefined(openPort.Port))
                            collector.Error("content.field.invalid", $"Program '{program.Id}' has an unknown port.", "programs", program.Id, $"{effectPath}/port");
                        else if (!openedPorts.Add(openPort.Port))
                            collector.Error("content.duplicate-id", $"Program '{program.Id}' contains duplicate port '{openPort.Port}'.", "programs", program.Id, $"{effectPath}/port");
                        break;
                    case NullByte.Core.Gameplay.Programs.GrantUnlockEffect grant:
                        if (string.IsNullOrWhiteSpace(grant.UnlockId))
                            collector.Error("content.field.required", $"Program '{program.Id}' requires a non-empty unlock ID.", "programs", program.Id, $"{effectPath}/unlockId");
                        else if (!grantedUnlocks.Add(grant.UnlockId))
                            collector.Error("content.duplicate-id", $"Program '{program.Id}' contains duplicate unlock '{grant.UnlockId}'.", "programs", program.Id, $"{effectPath}/unlockId");
                        else if (!unlockIds.Contains(grant.UnlockId))
                            collector.Error("content.reference.missing", $"Program '{program.Id}' effect 'grantUnlock' references unknown unlock '{grant.UnlockId}'.", "programs", program.Id, $"{effectPath}/unlockId");
                        break;
                    default:
                        collector.Error("content.field.invalid", $"Program '{program.Id}' has an unsupported effect type.", "programs", program.Id, effectPath);
                        break;
                }
            }
        }
    }

    private static void ValidateUnlocksAndGuides(GameContent content, IssueCollector collector)
    {
        if (content.Unlocks.IsDefault)
        {
            collector.Error("content.field.required", "Unlocks cannot be default.", "narrative", jsonPath: "/unlocks");
            return;
        }
        if (content.JournalGuideEntries.IsDefault)
            collector.Error("content.field.required", "Journal guide entries cannot be default.", "narrative", jsonPath: "/journalGuideEntries");

        var unlockIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < content.Unlocks.Length; index++)
        {
            var unlock = content.Unlocks[index];
            var path = $"/unlocks/{index}";
            if (unlock is null)
            {
                collector.Error("content.null-entry", "Unlocks cannot contain null values.", "narrative", jsonPath: path);
                continue;
            }
            if (string.IsNullOrWhiteSpace(unlock.Id) || unlock.Id != unlock.Id.Trim())
                collector.Error("content.field.invalid", "Unlock IDs must be non-empty and trimmed.", "narrative", unlock.Id, $"{path}/id");
            else if (!unlockIds.Add(unlock.Id))
                collector.Error("content.duplicate-id", $"Duplicate unlock ID '{unlock.Id}'.", "narrative", unlock.Id, $"{path}/id");
            if (string.IsNullOrWhiteSpace(unlock.Name))
                collector.Error("content.field.required", $"Unlock '{unlock.Id}' requires a name.", "narrative", unlock.Id, $"{path}/name");
            if (string.IsNullOrWhiteSpace(unlock.Description))
                collector.Error("content.field.required", $"Unlock '{unlock.Id}' requires a description.", "narrative", unlock.Id, $"{path}/description");
        }

        if (content.JournalGuideEntries.IsDefault)
            return;
        var guideIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < content.JournalGuideEntries.Length; index++)
        {
            var entry = content.JournalGuideEntries[index];
            var path = $"/journalGuideEntries/{index}";
            if (entry is null)
            {
                collector.Error("content.null-entry", "Journal guide entries cannot contain null values.", "narrative", jsonPath: path);
                continue;
            }
            if (string.IsNullOrWhiteSpace(entry.Id) || entry.Id != entry.Id.Trim())
                collector.Error("content.field.invalid", "Journal guide entry IDs must be non-empty and trimmed.", "narrative", entry.Id, $"{path}/id");
            else if (!guideIds.Add(entry.Id))
                collector.Error("content.duplicate-id", $"Duplicate journal guide entry ID '{entry.Id}'.", "narrative", entry.Id, $"{path}/id");
            if (string.IsNullOrWhiteSpace(entry.Title))
                collector.Error("content.field.required", $"Journal guide entry '{entry.Id}' requires a title.", "narrative", entry.Id, $"{path}/title");
            if (string.IsNullOrWhiteSpace(entry.Content))
                collector.Error("content.field.required", $"Journal guide entry '{entry.Id}' requires content.", "narrative", entry.Id, $"{path}/content");
            if (entry.RequiredUnlockIds.IsDefault)
            {
                collector.Error("content.field.required", $"Journal guide entry '{entry.Id}' requires an unlock ID collection.", "narrative", entry.Id, $"{path}/requiredUnlockIds");
                continue;
            }
            var required = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var unlockIndex = 0; unlockIndex < entry.RequiredUnlockIds.Length; unlockIndex++)
            {
                var unlockId = entry.RequiredUnlockIds[unlockIndex];
                var unlockPath = $"{path}/requiredUnlockIds/{unlockIndex}";
                if (string.IsNullOrWhiteSpace(unlockId))
                    collector.Error("content.field.required", $"Journal guide entry '{entry.Id}' contains an empty unlock ID.", "narrative", entry.Id, unlockPath);
                else if (!required.Add(unlockId))
                    collector.Error("content.duplicate-id", $"Journal guide entry '{entry.Id}' contains duplicate unlock ID '{unlockId}'.", "narrative", entry.Id, unlockPath);
                else if (!unlockIds.Contains(unlockId))
                    collector.Error("content.reference.missing", $"Journal guide entry '{entry.Id}' references unknown unlock '{unlockId}'.", "narrative", entry.Id, unlockPath);
            }
        }
    }

    private static void ValidateRules(GameContent content, IssueCollector collector)
    {
        if (content.Rules.IsDefault)
        {
            collector.Error("content.field.required", "Rules cannot be default.", "eventRules", jsonPath: "/rules");
            return;
        }
        var ruleIds = new HashSet<string>(StringComparer.Ordinal);
        for (var ruleIndex = 0; ruleIndex < content.Rules.Length; ruleIndex++)
        {
            var rule = content.Rules[ruleIndex];
            var path = $"/rules/{ruleIndex}";
            if (rule is null)
            {
                collector.Error("content.null-entry", "Rules cannot contain null values.", "eventRules", jsonPath: path);
                continue;
            }
            var id = rule.Id;
            if (string.IsNullOrWhiteSpace(id) || id != id.Trim())
                collector.Error("content.field.invalid", "Rule IDs must be non-empty and trimmed.", "eventRules", id, $"{path}/id");
            else if (!ruleIds.Add(id))
                collector.Error("content.duplicate-id", $"Duplicate rule ID '{id}'.", "eventRules", id, $"{path}/id");
            if (!Enum.IsDefined(rule.Lifetime))
                collector.Error("content.field.invalid", $"Rule '{id}' has an unknown lifetime.", "eventRules", id, $"{path}/lifetime");
            if (rule.Milestone && rule.Repeatable && (rule.Effects.IsDefaultOrEmpty))
            {
                collector.Warning(
                    "content.warning.repeatable-milestone-empty-effects",
                    $"Rule '{id}' is a repeatable milestone without any effects; repeated completions have no visible result.",
                    "eventRules",
                    id,
                    $"{path}/repeatable");
            }
            if (rule.Triggers.IsDefaultOrEmpty)
            {
                collector.Error("content.field.required", $"Rule '{id}' requires at least one trigger event.", "eventRules", id, $"{path}/trigger/events");
            }
            else
            {
                for (var triggerIndex = 0; triggerIndex < rule.Triggers.Length; triggerIndex++)
                {
                    var trigger = rule.Triggers[triggerIndex];
                    var triggerPath = $"{path}/trigger/events/{triggerIndex}";
                    if (trigger is null)
                    {
                        collector.Error("content.null-entry", $"Rule '{id}' contains a null trigger.", "eventRules", id, triggerPath);
                        continue;
                    }
                    if (string.IsNullOrWhiteSpace(trigger.Event) || trigger.Event != trigger.Event.Trim())
                    {
                        collector.Error("content.field.invalid", $"Rule '{id}' trigger events must be non-empty identifiers.", "eventRules", id, $"{triggerPath}/event");
                        continue;
                    }
                    if (!EventCatalogue.TryGetEvent(trigger.Event, out var eventDefinition))
                    {
                        collector.Error("content.rule.event.unknown", $"Rule '{id}' references unknown event '{trigger.Event}'.", "eventRules", id, $"{triggerPath}/event");
                        continue;
                    }
                    if (!trigger.Filters.IsDefaultOrEmpty)
                    {
                        for (var filterIndex = 0; filterIndex < trigger.Filters.Length; filterIndex++)
                        {
                            ValidateRuleFilter(
                                id,
                                eventDefinition,
                                trigger.Filters[filterIndex],
                                $"{triggerPath}/filters/{filterIndex}",
                                collector);
                        }
                    }
                }
            }

            if (rule.Requirements is not null)
            {
                ValidateConditionShape(
                    rule.Requirements,
                    "eventRules",
                    id,
                    $"{path}/requirements",
                    ConditionContext.Rule,
                    $"Rule '{id}' requirements",
                    collector);
            }

            if (rule.Effects.IsDefault)
            {
                collector.Error("content.field.required", $"Rule '{id}' requires an effects collection.", "eventRules", id, $"{path}/effects");
            }
            else
            {
                for (var effectIndex = 0; effectIndex < rule.Effects.Length; effectIndex++)
                {
                    var effect = rule.Effects[effectIndex];
                    if (effect is null)
                    {
                        collector.Error("content.null-entry", $"Rule '{id}' contains a null effect.", "eventRules", id, $"{path}/effects/{effectIndex}");
                        continue;
                    }
                    ValidateRuleEffect(id, effect, $"{path}/effects/{effectIndex}", collector);
                }
            }
        }
    }

    private static void ValidateRuleFilter(
        string ruleId,
        EventTypeDefinition eventDefinition,
        EventFilterDefinition? filter,
        string path,
        IssueCollector collector)
    {
        if (filter is null)
        {
            collector.Error("content.null-entry", $"Rule '{ruleId}' contains a null event filter.", "eventRules", ruleId, path);
            return;
        }
        if (string.IsNullOrWhiteSpace(filter.Property) || filter.Property != filter.Property.Trim())
        {
            collector.Error("content.field.invalid", $"Rule '{ruleId}' filter properties must be non-empty identifiers.", "eventRules", ruleId, $"{path}/property");
            return;
        }

        var property = eventDefinition.Properties.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, filter.Property, StringComparison.Ordinal));
        if (property is null)
        {
            collector.Error(
                "content.rule.filter.property",
                $"Rule '{ruleId}' references unknown filter property '{filter.Property}' on event '{eventDefinition.Id}'.",
                "eventRules",
                ruleId,
                $"{path}/property");
            return;
        }
        if (!Enum.IsDefined(filter.Operator) || !property.Operators.Contains(filter.Operator))
        {
            collector.Error(
                "content.rule.filter.operator",
                $"Rule '{ruleId}' uses unsupported operator '{filter.Operator}' for property '{filter.Property}' on event '{eventDefinition.Id}'.",
                "eventRules",
                ruleId,
                $"{path}/operator");
            return;
        }
        if (filter.Comparison is { } comparison)
        {
            if (!Enum.IsDefined(comparison))
            {
                collector.Error(
                    "content.rule.filter.comparison",
                    $"Rule '{ruleId}' filter for property '{filter.Property}' has an unknown string comparison.",
                    "eventRules",
                    ruleId,
                    $"{path}/comparison");
            }
            else if (!property.AllowsStringComparison || property.Type != RuleFieldType.String)
            {
                collector.Error(
                    "content.rule.filter.comparison",
                    $"Rule '{ruleId}' filter for non-string property '{filter.Property}' on event '{eventDefinition.Id}' cannot specify a comparison.",
                    "eventRules",
                    ruleId,
                    $"{path}/comparison");
            }
        }

        if (filter.Operator == RuleFilterOperator.In)
        {
            if (filter.Value is not null)
            {
                collector.Error(
                    "content.rule.filter.shape",
                    $"Rule '{ruleId}' filter for property '{filter.Property}' with operator 'In' must use 'values' instead of 'value'.",
                    "eventRules",
                    ruleId,
                    $"{path}/value");
            }
            if (filter.Values.IsDefaultOrEmpty)
            {
                collector.Error(
                    "content.rule.filter.value",
                    $"Rule '{ruleId}' filter for property '{filter.Property}' with operator 'In' requires at least one value.",
                    "eventRules",
                    ruleId,
                    $"{path}/values");
                return;
            }
            for (var index = 0; index < filter.Values.Length; index++)
            {
                var value = filter.Values[index];
                if (value is null)
                {
                    collector.Error(
                        "content.rule.filter.value",
                        $"Rule '{ruleId}' filter for property '{filter.Property}' contains a null value.",
                        "eventRules",
                        ruleId,
                        $"{path}/values/{index}");
                    continue;
                }
                ValidateRuleFilterValue(ruleId, eventDefinition, property, value, $"{path}/values/{index}", collector);
            }
            return;
        }

        if (filter.Value is null)
        {
            collector.Error(
                "content.rule.filter.value",
                $"Rule '{ruleId}' filter for property '{filter.Property}' with operator '{filter.Operator}' requires a value.",
                "eventRules",
                ruleId,
                $"{path}/value");
            return;
        }
        if (!filter.Values.IsDefaultOrEmpty)
        {
            collector.Error(
                "content.rule.filter.shape",
                $"Rule '{ruleId}' filter for property '{filter.Property}' uses 'values' only with operator 'In'.",
                "eventRules",
                ruleId,
                $"{path}/values");
            return;
        }
        ValidateRuleFilterValue(ruleId, eventDefinition, property, filter.Value, $"{path}/value", collector);
    }

    private static void ValidateRuleFilterValue(
        string ruleId,
        EventTypeDefinition eventDefinition,
        EventPropertyDefinition property,
        RuleFilterValue value,
        string path,
        IssueCollector collector)
    {
        switch (property.Type)
        {
            case RuleFieldType.Boolean:
                if (value is not RuleBooleanFilterValue)
                    collector.Error("content.rule.filter.value", IncompatibleFilterValueMessage(ruleId, eventDefinition, property, value), "eventRules", ruleId, path);
                break;
            case RuleFieldType.String:
                if (value is not RuleStringFilterValue text)
                {
                    collector.Error("content.rule.filter.value", IncompatibleFilterValueMessage(ruleId, eventDefinition, property, value), "eventRules", ruleId, path);
                    break;
                }
                if (!property.AllowedValues.IsDefaultOrEmpty &&
                    !property.AllowedValues.Contains(text.Value, StringComparer.Ordinal))
                {
                    collector.Error(
                        "content.rule.filter.value",
                        $"Rule '{ruleId}' filter value '{text.Value}' is not allowed for property '{property.Name}' on event '{eventDefinition.Id}'.",
                        "eventRules",
                        ruleId,
                        path);
                }
                break;
            case RuleFieldType.Integer:
                if (value is not RuleNumberFilterValue integer || decimal.Truncate(integer.Value) != integer.Value)
                    collector.Error("content.rule.filter.value", IncompatibleFilterValueMessage(ruleId, eventDefinition, property, value), "eventRules", ruleId, path);
                break;
            case RuleFieldType.Number:
                if (value is not RuleNumberFilterValue)
                    collector.Error("content.rule.filter.value", IncompatibleFilterValueMessage(ruleId, eventDefinition, property, value), "eventRules", ruleId, path);
                break;
            default:
                collector.Error("content.rule.filter.value", IncompatibleFilterValueMessage(ruleId, eventDefinition, property, value), "eventRules", ruleId, path);
                break;
        }
    }

    private static string IncompatibleFilterValueMessage(
        string ruleId,
        EventTypeDefinition eventDefinition,
        EventPropertyDefinition property,
        RuleFilterValue value) =>
        $"Rule '{ruleId}' filter value of type '{value.GetType().Name}' is incompatible with property '{property.Name}' on event '{eventDefinition.Id}'.";

    private static void ValidateRuleEffect(string ruleId, RuleEffect effect, string path, IssueCollector collector)
    {
        if (!EffectCatalogue.TryGetDefinition(effect, out var definition))
        {
            collector.Error(
                "content.rule.effect.unknown",
                $"Rule '{ruleId}' uses unknown effect type '{effect.GetType().Name}'.",
                "eventRules",
                ruleId,
                $"{path}/type");
            return;
        }

        switch (effect)
        {
            case NullByte.Core.Gameplay.EventRules.GrantUnlockEffect grantUnlock:
                RequireRuleEffectReference(ruleId, definition.Id, "unlockId", grantUnlock.UnlockId, $"{path}/unlockId", collector);
                if (!string.IsNullOrWhiteSpace(grantUnlock.UnlockId) &&
                    !UnlockExists(grantUnlock.UnlockId, collector.Content))
                {
                    collector.Error(
                        "content.reference.missing",
                        $"Rule '{ruleId}' effect '{definition.Id}' references unknown unlock '{grantUnlock.UnlockId}'.",
                        "eventRules",
                        ruleId,
                        $"{path}/unlockId");
                }
                break;
            case LogEntryEffect logEntry:
                RequireRuleEffectReference(ruleId, definition.Id, "entryId", logEntry.EntryId, $"{path}/entryId", collector);
                if (!string.IsNullOrWhiteSpace(logEntry.EntryId) &&
                    !NarrativeEntryExists(logEntry.EntryId, collector.Content))
                {
                    collector.Error(
                        "content.reference.missing",
                        $"Rule '{ruleId}' effect '{definition.Id}' references unknown narrative entry '{logEntry.EntryId}'.",
                        "eventRules",
                        ruleId,
                        $"{path}/entryId");
                }
                break;
            case RecordDiscoveryEffect recordDiscovery:
                RequireRuleEffectReference(ruleId, definition.Id, "discoveryId", recordDiscovery.DiscoveryId, $"{path}/discoveryId", collector);
                if (!string.IsNullOrWhiteSpace(recordDiscovery.DiscoveryId) &&
                    !DiscoveryExists(recordDiscovery.DiscoveryId, collector.Content))
                {
                    collector.Error(
                        "content.reference.missing",
                        $"Rule '{ruleId}' effect '{definition.Id}' references unknown discovery '{recordDiscovery.DiscoveryId}'.",
                        "eventRules",
                        ruleId,
                        $"{path}/discoveryId");
                }
                break;
            case QueueDialogueSceneEffect queueDialogue:
                RequireRuleEffectReference(ruleId, definition.Id, "entryId", queueDialogue.EntryId, $"{path}/entryId", collector);
                if (!string.IsNullOrWhiteSpace(queueDialogue.EntryId) &&
                    !DialogueExists(queueDialogue.EntryId, collector.Content))
                {
                    collector.Error(
                        "content.reference.missing",
                        $"Rule '{ruleId}' effect '{definition.Id}' references unknown dialogue entry '{queueDialogue.EntryId}'.",
                        "eventRules",
                        ruleId,
                        $"{path}/entryId");
                }
                break;
            case EvaluateFactionInvitationsEffect:
                break;
            default:
                collector.Error(
                    "content.rule.effect.unknown",
                    $"Rule '{ruleId}' uses unknown effect type '{effect.GetType().Name}'.",
                    "eventRules",
                    ruleId,
                    $"{path}/type");
                break;
        }
    }

    private static void RequireRuleEffectReference(
        string ruleId,
        string effectId,
        string property,
        string? value,
        string path,
        IssueCollector collector)
    {
        if (string.IsNullOrWhiteSpace(value) || value != value.Trim())
        {
            collector.Error(
                "content.field.required",
                $"Rule '{ruleId}' effect '{effectId}' requires a non-empty trimmed '{property}'.",
                "eventRules",
                ruleId,
                path);
        }
    }

    private static void ValidateConditionShape(
        NarrativeCondition? condition,
        string section,
        string definitionId,
        string path,
        ConditionContext context,
        string owner,
        IssueCollector collector)
    {
        if (condition is null)
        {
            collector.Error("content.condition.type", $"{owner} has a null condition.", section, definitionId, path);
            return;
        }
        var conditionId = ConditionCatalogue.GetIdentifier(condition);
        if (conditionId is null)
        {
            collector.Error("content.condition.type", $"{owner} uses an unknown condition type.", section, definitionId, path);
            return;
        }
        if (!ConditionCatalogue.IsAllowed(condition, context))
            collector.Error(
                "content.condition.context",
                $"{owner} uses condition '{conditionId}', which is not allowed in {context} context.",
                section,
                definitionId,
                path);

        switch (condition)
        {
            case AllOfCondition allOf:
                ValidateConditionList(allOf.Conditions, section, definitionId, $"{path}/conditions", context, owner, collector);
                break;
            case AnyOfCondition anyOf:
                ValidateConditionList(anyOf.Conditions, section, definitionId, $"{path}/conditions", context, owner, collector);
                break;
            case NotCondition not:
                if (not.Condition is null)
                    collector.Error("content.condition.type", $"{owner} has a null inner condition.", section, definitionId, $"{path}/condition");
                else
                    ValidateConditionShape(not.Condition, section, definitionId, $"{path}/condition", context, owner, collector);
                break;
            case MilestoneCompletedCondition milestone:
                RequireConditionId(milestone.MilestoneId, "milestone", section, definitionId, $"{path}/milestoneId", owner, collector);
                break;
            case DialogueEntryCompletedCondition completed:
                RequireConditionId(completed.EntryId, "entry", section, definitionId, $"{path}/entryId", owner, collector);
                break;
            case DialogueChoiceRecordedCondition choice:
                RequireConditionId(choice.EntryId, "entry", section, definitionId, $"{path}/entryId", owner, collector);
                RequireConditionId(choice.ReplyId, "reply", section, definitionId, $"{path}/replyId", owner, collector);
                break;
            case DiscoveryReadCondition discovery:
                RequireConditionId(discovery.DiscoveryId, "discovery", section, definitionId, $"{path}/discoveryId", owner, collector);
                break;
            case CapabilityAvailableCondition capability:
                RequireConditionId(capability.CapabilityId, "capability", section, definitionId, $"{path}/capabilityId", owner, collector);
                break;
            case ProgramOwnedCondition program:
                RequireConditionId(program.ProgramId, "program", section, definitionId, $"{path}/programId", owner, collector);
                break;
            case FactionInvitationEligibleCondition:
                break;
            default:
                collector.Error("content.condition.type", $"{owner} uses an unknown condition type.", section, definitionId, path);
                break;
        }
    }

    private static void ValidateConditionList(
        ImmutableArray<NarrativeCondition> conditions,
        string section,
        string definitionId,
        string path,
        ConditionContext context,
        string owner,
        IssueCollector collector)
    {
        if (conditions.IsDefaultOrEmpty)
        {
            collector.Error("content.condition.type", $"{owner} requires at least one condition.", section, definitionId, path);
            return;
        }
        for (var index = 0; index < conditions.Length; index++)
        {
            var child = conditions[index];
            if (child is null)
                collector.Error("content.condition.type", $"{owner} contains a null condition.", section, definitionId, $"{path}/{index}");
            else
                ValidateConditionShape(child, section, definitionId, $"{path}/{index}", context, owner, collector);
        }
    }

    private static void RequireConditionId(
        string? value,
        string kind,
        string section,
        string definitionId,
        string path,
        string owner,
        IssueCollector collector)
    {
        if (string.IsNullOrWhiteSpace(value) || value != value.Trim())
            collector.Error("content.field.required", $"{owner} requires a non-empty trimmed {kind} ID.", section, definitionId, path);
    }

    private static void ValidateDialogueConditionReferences(GameContent content, IssueCollector collector)
    {
        if (content.Dialogues.IsDefault)
            return;
        var milestoneIds = MilestoneIds(content);
        for (var dialogueIndex = 0; dialogueIndex < content.Dialogues.Length; dialogueIndex++)
        {
            var entry = content.Dialogues[dialogueIndex];
            if (entry is null)
                continue;
            var path = $"/dialogues/{dialogueIndex}";
            if (entry.Requirements is not null)
            {
                ValidateConditionReferences(
                    entry.Requirements,
                    "narrative",
                    entry.Id,
                    $"{path}/requirements",
                    $"Dialogue entry '{entry.Id}' requirements",
                    content,
                    milestoneIds,
                    collector);
            }
            if (entry.Nodes.IsDefault)
                continue;
            for (var nodeIndex = 0; nodeIndex < entry.Nodes.Length; nodeIndex++)
            {
                var node = entry.Nodes[nodeIndex];
                if (node is null || node.Additions.IsDefault)
                    continue;
                for (var additionIndex = 0; additionIndex < node.Additions.Length; additionIndex++)
                {
                    var addition = node.Additions[additionIndex];
                    if (addition?.Condition is null)
                        continue;
                    ValidateConditionReferences(
                        addition.Condition,
                        "narrative",
                        entry.Id,
                        $"{path}/nodes/{nodeIndex}/additions/{additionIndex}/condition",
                        $"Dialogue entry '{entry.Id}' addition '{addition.Id}'",
                        content,
                        milestoneIds,
                        collector);
                }
            }
        }
    }

    private static void ValidateRuleConditionReferences(GameContent content, IssueCollector collector)
    {
        if (content.Rules.IsDefault)
            return;
        var milestoneIds = MilestoneIds(content);
        for (var ruleIndex = 0; ruleIndex < content.Rules.Length; ruleIndex++)
        {
            var rule = content.Rules[ruleIndex];
            if (rule?.Requirements is null)
                continue;
            ValidateConditionReferences(
                rule.Requirements,
                "eventRules",
                rule.Id,
                $"/rules/{ruleIndex}/requirements",
                $"Rule '{rule.Id}' requirements",
                content,
                milestoneIds,
                collector);
        }
    }

    private static HashSet<string> MilestoneIds(GameContent content)
    {
        if (content.Rules.IsDefault)
            return new HashSet<string>(StringComparer.Ordinal);
        return content.Rules
            .Where(rule => rule is not null && rule.Milestone && !string.IsNullOrWhiteSpace(rule.Id))
            .Select(rule => rule.Id)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static void ValidateConditionReferences(
        NarrativeCondition condition,
        string section,
        string definitionId,
        string path,
        string owner,
        GameContent content,
        HashSet<string> milestoneIds,
        IssueCollector collector)
    {
        switch (condition)
        {
            case AllOfCondition allOf when !allOf.Conditions.IsDefault:
                for (var index = 0; index < allOf.Conditions.Length; index++)
                {
                    if (allOf.Conditions[index] is { } child)
                        ValidateConditionReferences(child, section, definitionId, $"{path}/conditions/{index}", owner, content, milestoneIds, collector);
                }
                break;
            case AnyOfCondition anyOf when !anyOf.Conditions.IsDefault:
                for (var index = 0; index < anyOf.Conditions.Length; index++)
                {
                    if (anyOf.Conditions[index] is { } child)
                        ValidateConditionReferences(child, section, definitionId, $"{path}/conditions/{index}", owner, content, milestoneIds, collector);
                }
                break;
            case NotCondition not when not.Condition is not null:
                ValidateConditionReferences(not.Condition, section, definitionId, $"{path}/condition", owner, content, milestoneIds, collector);
                break;
            case MilestoneCompletedCondition milestone when !string.IsNullOrWhiteSpace(milestone.MilestoneId):
                if (!milestoneIds.Contains(milestone.MilestoneId))
                    collector.Error(
                        "content.reference.missing",
                        $"{owner} references unknown milestone '{milestone.MilestoneId}'.",
                        section,
                        definitionId,
                        $"{path}/milestoneId");
                break;
            case DialogueEntryCompletedCondition completed when !string.IsNullOrWhiteSpace(completed.EntryId):
                if (!DialogueExists(completed.EntryId, content))
                    collector.Error(
                        "content.reference.missing",
                        $"{owner} references unknown dialogue entry '{completed.EntryId}'.",
                        section,
                        definitionId,
                        $"{path}/entryId");
                break;
            case DialogueChoiceRecordedCondition choice when !string.IsNullOrWhiteSpace(choice.EntryId):
                var choiceEntry = FindDialogueEntry(content, choice.EntryId);
                if (choiceEntry is null)
                {
                    collector.Error(
                        "content.reference.missing",
                        $"{owner} references unknown dialogue entry '{choice.EntryId}'.",
                        section,
                        definitionId,
                        $"{path}/entryId");
                }
                else if (!string.IsNullOrWhiteSpace(choice.ReplyId) &&
                         !DialogueContainsReply(choiceEntry, choice.ReplyId))
                {
                    collector.Error(
                        "content.reference.missing",
                        $"{owner} references unknown reply '{choice.ReplyId}' in dialogue entry '{choice.EntryId}'.",
                        section,
                        definitionId,
                        $"{path}/replyId");
                }
                break;
            case DiscoveryReadCondition discovery when !string.IsNullOrWhiteSpace(discovery.DiscoveryId):
                if (!DiscoveryExists(discovery.DiscoveryId, content))
                    collector.Error(
                        "content.reference.missing",
                        $"{owner} references unknown discovery '{discovery.DiscoveryId}'.",
                        section,
                        definitionId,
                        $"{path}/discoveryId");
                break;
            case CapabilityAvailableCondition capability when !string.IsNullOrWhiteSpace(capability.CapabilityId):
                if (!UnlockExists(capability.CapabilityId, content))
                    collector.Error(
                        "content.reference.missing",
                        $"{owner} references unknown capability '{capability.CapabilityId}'.",
                        section,
                        definitionId,
                        $"{path}/capabilityId");
                break;
            case ProgramOwnedCondition program when !string.IsNullOrWhiteSpace(program.ProgramId):
                if (!ProgramExists(program.ProgramId, content))
                    collector.Error(
                        "content.reference.missing",
                        $"{owner} references unknown program '{program.ProgramId}'.",
                        section,
                        definitionId,
                        $"{path}/programId");
                break;
            case FactionInvitationEligibleCondition:
            default:
                break;
        }
    }

    private static void ValidateSkillRates(
        ImmutableDictionary<string, double>? rates,
        string section,
        string? definitionId,
        string path,
        string owner,
        string parameterName,
        IssueCollector collector)
    {
        if (rates is null || rates.IsEmpty)
        {
            collector.Error("content.field.required", $"{owner} requires at least one skill rate.", section, definitionId, path, parameterName);
            return;
        }
        foreach (var (skillId, rate) in rates)
        {
            if (!SkillIds.IsKnown(skillId))
                collector.Error("content.reference.missing", $"{owner} references unknown skill '{skillId}'.", section, definitionId, $"{path}/{EscapePath(skillId)}", parameterName);
            if (!double.IsFinite(rate) || rate < 0d)
                collector.Range("content.field.range", $"{owner} skill rate for '{skillId}' must be finite and non-negative.", section, $"{path}/{EscapePath(skillId)}", parameterName);
        }
    }

    private static void ValidateSkillWeights(
        ImmutableDictionary<string, double>? weights,
        string section,
        string? definitionId,
        string path,
        string owner,
        string parameterName,
        IssueCollector collector)
    {
        if (weights is null || weights.IsEmpty)
        {
            collector.Error("content.field.required", $"{owner} requires at least one skill weight.", section, definitionId, path, parameterName);
            return;
        }
        var total = 0d;
        foreach (var (skillId, weight) in weights)
        {
            if (!SkillIds.IsKnown(skillId))
                collector.Error("content.reference.missing", $"{owner} references unknown skill '{skillId}'.", section, definitionId, $"{path}/{EscapePath(skillId)}", parameterName);
            if (!double.IsFinite(weight) || weight < 0d)
                collector.Range("content.field.range", $"{owner} skill weight for '{skillId}' must be finite and non-negative.", section, $"{path}/{EscapePath(skillId)}", parameterName);
            total += weight;
        }
        if (!double.IsFinite(total) || total <= 0d)
            collector.Error("content.field.invalid", $"{owner} requires at least one positive skill weight.", section, definitionId, path, parameterName);
    }

    private static void ValidateSkillMap(
        ImmutableDictionary<string, int>? levels,
        string section,
        string? definitionId,
        string path,
        string owner,
        string parameterName,
        IssueCollector collector)
    {
        if (levels is null)
        {
            collector.Error("content.field.required", $"{owner} requires a skill map.", section, definitionId, path, parameterName);
            return;
        }
        foreach (var (skillId, level) in levels)
        {
            if (!SkillIds.IsKnown(skillId))
                collector.Error("content.reference.missing", $"{owner} references unknown skill '{skillId}'.", section, definitionId, $"{path}/{EscapePath(skillId)}", parameterName);
            if (level < 0)
                collector.Range("content.field.range", $"{owner} skill requirements cannot be negative.", section, $"{path}/{EscapePath(skillId)}", parameterName);
        }
    }

    private static void ValidateRequirements(
        Requirements requirements,
        string section,
        string? definitionId,
        string path,
        string owner,
        HashSet<string> companyIds,
        IReadOnlyCollection<string>? knownServerHostnames,
        string parameterName,
        IssueCollector collector)
    {
        if (requirements.Skills is null)
            collector.Error("content.field.required", $"{owner} requirements require a skill map.", section, definitionId, $"{path}/skills", parameterName);
        else
            ValidateSkillMap(requirements.Skills, section, definitionId, $"{path}/skills", owner, parameterName, collector);
        if (requirements.Money < 0m)
            collector.Range("content.field.range", $"{owner} money requirements cannot be negative.", section, $"{path}/money", parameterName);
        if (requirements.InstalledAugmentations < 0)
            collector.Range("content.field.range", $"{owner} augmentation requirements cannot be negative.", section, $"{path}/installedAugmentations", parameterName);

        var knownHostnames = knownServerHostnames?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seenServers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!requirements.BackdooredServers.IsDefault)
        {
            for (var index = 0; index < requirements.BackdooredServers.Length; index++)
            {
                var hostname = requirements.BackdooredServers[index];
                var serverPath = $"{path}/backdooredServers/{index}";
                if (string.IsNullOrWhiteSpace(hostname) || hostname != hostname.Trim())
                    collector.Error("content.field.invalid", $"{owner} contains an invalid backdoored server hostname.", section, definitionId, serverPath, parameterName);
                else if (!seenServers.Add(hostname))
                    collector.Error("content.duplicate-id", $"{owner} contains duplicate backdoored server '{hostname}'.", section, definitionId, serverPath, parameterName);
                else if (knownHostnames is not null && !knownHostnames.Contains(hostname))
                    collector.Error("content.reference.missing", $"{owner} references unknown server '{hostname}'.", section, definitionId, serverPath, parameterName);
            }
        }

        foreach (var (companyId, threshold) in requirements.CompanyReputationRequirements)
        {
            var companyPath = $"{path}/companyReputation/{EscapePath(companyId)}";
            if (string.IsNullOrWhiteSpace(companyId) || companyId != companyId.Trim())
                collector.Error("content.field.invalid", $"{owner} contains an invalid company reputation company ID.", section, definitionId, companyPath, parameterName);
            else if (!companyIds.Contains(companyId))
                collector.Error("content.reference.missing", $"{owner} references unknown company '{companyId}'.", section, definitionId, companyPath, parameterName);
            if (!double.IsFinite(threshold) || threshold < 0d)
                collector.Range("content.field.range", $"{owner} company reputation requirements must be finite and non-negative.", section, companyPath, parameterName);
        }
    }

    private static bool UnlockExists(string? id, GameContent content) =>
        !string.IsNullOrWhiteSpace(id) &&
        !content.Unlocks.IsDefault &&
        content.Unlocks.Any(unlock =>
            unlock is not null && string.Equals(unlock.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    private static bool NarrativeEntryExists(string? id, GameContent content) =>
        !string.IsNullOrWhiteSpace(id) &&
        !content.NarrativeEntries.IsDefault &&
        content.NarrativeEntries.Any(entry =>
            entry is not null && string.Equals(entry.Id, id, StringComparison.Ordinal));

    private static bool DiscoveryExists(string? id, GameContent content) =>
        !string.IsNullOrWhiteSpace(id) &&
        !content.Discoveries.IsDefault &&
        content.Discoveries.Any(discovery =>
            discovery is not null && string.Equals(discovery.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    private static bool DialogueExists(string? id, GameContent content) =>
        FindDialogueEntry(content, id) is not null;

    private static DialogueEntryDefinition? FindDialogueEntry(GameContent content, string? id) =>
        string.IsNullOrWhiteSpace(id) || content.Dialogues.IsDefault
            ? null
            : content.Dialogues.FirstOrDefault(entry =>
                entry is not null && string.Equals(entry.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    private static bool DialogueContainsReply(DialogueEntryDefinition entry, string replyId)
    {
        if (entry.Nodes.IsDefault)
            return false;
        foreach (var node in entry.Nodes)
        {
            if (node?.Replies.IsDefault != false)
                continue;
            if (node.Replies.Any(reply =>
                    reply is not null && string.Equals(reply.Id, replyId, StringComparison.OrdinalIgnoreCase)))
                return true;
        }
        return false;
    }

    private static bool ProgramExists(string? id, GameContent content) =>
        !string.IsNullOrWhiteSpace(id) &&
        !content.Programs.IsDefault &&
        content.Programs.Any(program =>
            program is not null && string.Equals(program.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string JsonPath(string property) => "/" + char.ToLowerInvariant(property[0]) + property[1..];

    private static string EscapePath(string token) =>
        token.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    private sealed class IssueCollector
    {
        private readonly List<ContentValidationDiagnostic> diagnostics = [];

        public GameContent Content { get; set; } = new();

        public void Error(
            string code,
            string message,
            string section,
            string? definitionId = null,
            string? jsonPath = null,
            string? parameterName = null)
        {
            diagnostics.Add(new ContentValidationDiagnostic(
                ContentValidationSeverity.Error,
                code,
                message,
                section,
                definitionId,
                jsonPath,
                IsRangeError: false,
                parameterName));
        }

        public void Range(
            string code,
            string message,
            string section,
            string? jsonPath,
            string? parameterName = null,
            string? definitionId = null)
        {
            diagnostics.Add(new ContentValidationDiagnostic(
                ContentValidationSeverity.Error,
                code,
                message,
                section,
                definitionId,
                jsonPath,
                IsRangeError: true,
                parameterName));
        }

        public void Warning(
            string code,
            string message,
            string section,
            string? definitionId = null,
            string? jsonPath = null)
        {
            diagnostics.Add(new ContentValidationDiagnostic(
                ContentValidationSeverity.Warning,
                code,
                message,
                section,
                definitionId,
                jsonPath));
        }

        public IReadOnlyList<ContentValidationDiagnostic> ToArray() => diagnostics;
    }
}
