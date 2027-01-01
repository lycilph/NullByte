using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Programs;
using System.Text.Json;

namespace NullByte.Presentation.Content;

internal sealed record ContentManifest
{
    public required int FormatVersion { get; init; }

    public required NarrativeManifestSections Narrative { get; init; }

    public required ActivityManifestSections Activities { get; init; }

    public required string Factions { get; init; }

    public required string Augmentations { get; init; }

    public required string Hardware { get; init; }

    public required string Balance { get; init; }

    public required NetworkManifestSections Network { get; init; }

    public required string Programs { get; init; }

    public required string EventRules { get; init; }
}

internal sealed record NarrativeManifestSections
{
    public required string Entries { get; init; }

    public required string Discoveries { get; init; }

    public required string Dialogues { get; init; }

    public required string Unlocks { get; init; }

    public required string JournalGuideEntries { get; init; }
}

internal sealed record ActivityManifestSections
{
    public required string Facilities { get; init; }

    public required string Courses { get; init; }

    public required string Companies { get; init; }

    public required string Crimes { get; init; }
}

internal sealed record NetworkManifestSections
{
    public required string Setup { get; init; }

    public required string Servers { get; init; }

    public required string Connections { get; init; }

    public required string Files { get; init; }
}

internal sealed record NarrativeEntriesDocument
{
    public required NarrativeEntryDocument[] Entries { get; init; }
}

internal sealed record DiscoveriesDocument
{
    public required DiscoveryDocument[] Discoveries { get; init; }
}

internal sealed record DialoguesDocument
{
    public required DialogueEntryDocument[] Dialogues { get; init; }
}

internal sealed record UnlocksDocument
{
    public required UnlockDocument[] Unlocks { get; init; }
}

internal sealed record JournalGuideEntriesDocument
{
    public required JournalGuideEntryDocument[] JournalGuideEntries { get; init; }
}

internal sealed record NarrativeEntryDocument
{
    public required string Id { get; init; }

    public required string TextTemplate { get; init; }
}

internal sealed record DiscoveryDocument
{
    public required string Id { get; init; }

    public required string TextTemplate { get; init; }

    public required string Hostname { get; init; }

    public required string Path { get; init; }

    public string? Classification { get; init; }
}

internal sealed record DialogueEntryDocument
{
    public required string Id { get; init; }

    public required NullByte.Core.Content.DialogueEntryKind Kind { get; init; }

    public required string Act { get; init; }

    public required string Category { get; init; }

    public required string Title { get; init; }

    public required string RootNodeId { get; init; }

    public ConditionDocument? Requirements { get; init; }

    public string? PendingNotice { get; init; }

    public required DialogueNodeDocument[] Nodes { get; init; }
}

internal sealed record DialogueNodeDocument
{
    public required string Id { get; init; }

    public required string Text { get; init; }

    public required DialogueReplyDocument[] Replies { get; init; }

    public required DialogueAdditionDocument[] Additions { get; init; }
}

internal sealed record DialogueAdditionDocument
{
    public required string Id { get; init; }

    public required string Text { get; init; }

    public required ConditionDocument Condition { get; init; }
}

internal sealed record DialogueReplyDocument
{
    public required string Id { get; init; }

    public required string Text { get; init; }

    public string? NextNodeId { get; init; }
}

internal sealed record ConditionDocument
{
    public required string Type { get; init; }

    public ConditionDocument[]? Conditions { get; init; }

    public ConditionDocument? Condition { get; init; }

    public string? MilestoneId { get; init; }

    public string? EntryId { get; init; }

    public string? ReplyId { get; init; }

    public string? DiscoveryId { get; init; }

    public string? CapabilityId { get; init; }

    public string? ProgramId { get; init; }
}

internal sealed record EventRuleContentDocument
{
    public required EventRuleDocument[] Rules { get; init; }
}

internal sealed record EventRuleDocument
{
    public required string Id { get; init; }

    public bool Milestone { get; init; }

    public required EventRuleTriggerDocument Trigger { get; init; }

    public ConditionDocument? Requirements { get; init; }

    public required NullByte.Core.Gameplay.Lifetime Lifetime { get; init; }

    public bool Repeatable { get; init; }

    public bool TutorialOnly { get; init; }

    public required RuleEffectDocument[] Effects { get; init; }
}

internal sealed record EventRuleTriggerDocument
{
    public required EventRuleTriggerEventDocument[] Events { get; init; }
}

internal sealed record EventRuleTriggerEventDocument
{
    public required string Event { get; init; }

    public EventRuleFilterDocument[]? Filters { get; init; }
}

internal sealed record EventRuleFilterDocument
{
    public required string Property { get; init; }

    public required string Operator { get; init; }

    public JsonElement? Value { get; init; }

    public JsonElement? Values { get; init; }

    public string? Comparison { get; init; }
}

internal sealed record RuleEffectDocument
{
    public required string Type { get; init; }

    public string? UnlockId { get; init; }

    public string? EntryId { get; init; }

    public string? DiscoveryId { get; init; }
}

internal sealed record UnlockDocument
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Description { get; init; }

    public bool InitiallyAvailable { get; init; }
}

internal sealed record JournalGuideEntryDocument
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    public required string Content { get; init; }

    public required string[] RequiredUnlockIds { get; init; }
}

internal sealed record FacilitiesDocument
{
    public required FacilityDocument[] Facilities { get; init; }
}

internal sealed record CoursesDocument
{
    public required CourseDocument[] Courses { get; init; }
}

internal sealed record CompaniesDocument
{
    public required CompanyDocument[] Companies { get; init; }
}

internal sealed record CrimesDocument
{
    public required CrimeDocument[] Crimes { get; init; }
}

internal sealed record FacilityDocument
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required NullByte.Core.Content.FacilityKind Kind { get; init; }

    public required double ExperienceMultiplier { get; init; }

    public required decimal CostMultiplier { get; init; }
}

internal sealed record CourseDocument
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required NullByte.Core.Content.FacilityKind Kind { get; init; }

    public required decimal CostPerSecond { get; init; }

    public required Dictionary<string, double> ExperiencePerSecond { get; init; }

    public required string[] AllowedFacilityIds { get; init; }
}

internal sealed record CompanyDocument
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public required CompanyCareerDocument[] Careers { get; init; }
}

internal sealed record CompanyCareerDocument
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required CompanyRankDocument[] Ranks { get; init; }
}

internal sealed record CompanyRankDocument
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required decimal SalaryPerSecond { get; init; }

    public required double ReputationPerSecond { get; init; }

    public required Dictionary<string, double> ExperiencePerSecond { get; init; }

    public required Dictionary<string, double> ReputationWeights { get; init; }

    public required double ReputationSkillFloor { get; init; }

    public required double RequiredCompanyReputation { get; init; }

    public required Dictionary<string, int> RequiredSkills { get; init; }
}

internal sealed record RequirementsDocument
{
    public required Dictionary<string, int> Skills { get; init; }

    public required decimal Money { get; init; }

    public required int InstalledAugmentations { get; init; }

    public required string[] BackdooredServers { get; init; }

    public required Dictionary<string, double> CompanyReputation { get; init; }
}

internal sealed record CrimeDocument
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public required double DurationSeconds { get; init; }

    public required decimal Money { get; init; }

    public required double Difficulty { get; init; }

    public required Dictionary<string, double> Experience { get; init; }

    public required Dictionary<string, double> SuccessWeights { get; init; }
}

internal sealed record FactionContentDocument
{
    public required FactionDocument[] Factions { get; init; }
}

internal sealed record FactionDocument
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Description { get; init; }

    public required RequirementsDocument Requirements { get; init; }

    public required string[] Enemies { get; init; }

    public required FactionWorkKind[] WorkKinds { get; init; }
}

internal sealed record AugmentationContentDocument
{
    public required AugmentationDocument[] Augmentations { get; init; }
}

internal sealed record AugmentationDocument
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Description { get; init; }

    public required string[] SellerFactionIds { get; init; }

    public required decimal BasePrice { get; init; }

    public required double BaseReputation { get; init; }

    public required string[] Prerequisites { get; init; }

    public required Dictionary<string, double> Effects { get; init; }

    public required bool Repeatable { get; init; }
}

internal sealed record HardwareContentDocument
{
    public required HardwareDocument[] Hardware { get; init; }
}

internal sealed record HardwareDocument
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Description { get; init; }

    public required decimal Price { get; init; }

    public required HardwareOwnershipScope OwnershipScope { get; init; }

    public required string[] Prerequisites { get; init; }

    public required HardwareEffectDocument[] Effects { get; init; }
}

internal sealed record HardwareEffectDocument
{
    public required string Kind { get; init; }

    public string? FeatureId { get; init; }

    public string? UnlockId { get; init; }
}

internal sealed record BalanceDocument
{
    public required double HackChanceSkillFactor { get; init; }

    public required double HackingChanceMultiplier { get; init; }

    public required double HackingIntelligenceBonus { get; init; }

    public required double HackBalanceFactor { get; init; }

    public required double HackingMoneyMultiplier { get; init; }

    public required double HackSecurityIncrease { get; init; }

    public required double HackTimeMultiplier { get; init; }

    public required double HackDifficultyFactor { get; init; }

    public required double HackDifficultyBase { get; init; }

    public required double HackSkillBase { get; init; }

    public required double HackingSpeedMultiplier { get; init; }

    public required double HackingSkillMultiplier { get; init; }

    public required double StrengthSkillMultiplier { get; init; }

    public required double DefenseSkillMultiplier { get; init; }

    public required double DexteritySkillMultiplier { get; init; }

    public required double AgilitySkillMultiplier { get; init; }

    public required double CharismaSkillMultiplier { get; init; }

    public required double SkillLogarithmMultiplier { get; init; }

    public required double SkillExperienceOffset { get; init; }

    public required double SkillLevelOffset { get; init; }

    public required double BaseHackingExperience { get; init; }

    public required double FailedHackExperienceFactor { get; init; }

    public required double HackingExperienceDifficultyFactor { get; init; }

    public required double HackingExperienceMultiplier { get; init; }

    public required double UnfocusedRewardFactor { get; init; }

    public required double CrimeExperienceMultiplier { get; init; }

    public required double CrimeFailureExperienceFactor { get; init; }

    public required double CrimeSkillDivisor { get; init; }

    public required double CrimeMoneyMultiplier { get; init; }

    public required decimal ClassCostMultiplier { get; init; }

    public required double ClassExperienceMultiplier { get; init; }

    public required double JobSalaryMultiplier { get; init; }

    public required double JobExperienceMultiplier { get; init; }

    public required double JobReputationMultiplier { get; init; }

    public required double JobReputationSkillDivisor { get; init; }

    public required double FactionWorkReputationPerSecond { get; init; }

    public required double FactionReputationSkillDivisor { get; init; }

    public required double FactionFieldWorkFactor { get; init; }

    public required double FactionSecurityWorkFactor { get; init; }

    public required double FactionWorkExperiencePerSecond { get; init; }

    public required double FactionReputationMultiplier { get; init; }

    public required double FavorReputationBonusPerPoint { get; init; }

    public required double FavorReputationBase { get; init; }

    public required double FavorReputationGrowth { get; init; }

    public required double AugmentationPriceMultiplier { get; init; }

    public required double AugmentationReputationMultiplier { get; init; }

    public required double AugmentationQueuePriceGrowth { get; init; }

    public required double RepeatableAugmentationCostGrowth { get; init; }

    public required double GrowSecurityIncrease { get; init; }

    public required double WeakenSecurityDecrease { get; init; }

    public required double GrowDurationMultiplier { get; init; }

    public required double WeakenDurationMultiplier { get; init; }

    public required double BackdoorDurationMultiplier { get; init; }

    public required double AnalyzeDurationSeconds { get; init; }

    public required double ServerBaseGrowthIncrement { get; init; }

    public required double ServerMaximumGrowthRate { get; init; }

    public required double ServerGrowthMultiplier { get; init; }

    public required double BotnetProductionMultiplier { get; init; }

    public required double BotnetPurchaseCostMultiplier { get; init; }

    public required double BotnetProductionPerLevel { get; init; }

    public required double BotnetRamProductionBase { get; init; }

    public required double BotnetNodeBaseCost { get; init; }

    public required double BotnetNodeCostGrowth { get; init; }

    public required double BotnetLevelBaseCost { get; init; }

    public required double BotnetLevelCostGrowth { get; init; }

    public required double BotnetRamBaseCost { get; init; }

    public required double BotnetRamCostGrowth { get; init; }

    public required double BotnetCoreBaseCost { get; init; }

    public required double BotnetCoreCostGrowth { get; init; }

    public required int BotnetMaxLevel { get; init; }

    public required int BotnetMaxRam { get; init; }

    public required int BotnetMaxCores { get; init; }

    public required int CloudServerMaxCount { get; init; }

    public required double CloudServerBaseCost { get; init; }

    public required double CloudServerCostGrowth { get; init; }

    public required double CloudServerRamUpgradeBaseCost { get; init; }

    public required double CloudServerRamUpgradeCostGrowth { get; init; }

    public required decimal StartingMoney { get; init; }
}

internal sealed record NetworkSetupDocument
{
    public required string HomeServerId { get; init; }
}

internal sealed record ServersDocument
{
    public required ServerDocument[] Servers { get; init; }
}

internal sealed record ConnectionsDocument
{
    public required ConnectionDocument[] Connections { get; init; }
}

internal sealed record NetworkFilesDocument
{
    public required FileDocument[] Files { get; init; }
}

internal sealed record ServerDocument
{
    public required string Id { get; init; }

    public required string Hostname { get; init; }

    public required decimal StartingMoney { get; init; }

    public required decimal MaximumMoney { get; init; }

    public required double MinimumSecurity { get; init; }

    public required double StartingSecurity { get; init; }

    public required double BaseDifficulty { get; init; }

    public required int RequiredHackingLevel { get; init; }

    public required double GrowthParameter { get; init; }

    public required double RamGb { get; init; }

    public required ServerPort[] Ports { get; init; }

    public required int RequiredPorts { get; init; }

    public required bool StartingRootAccess { get; init; }
}

internal sealed record ConnectionDocument
{
    public required string From { get; init; }

    public required string To { get; init; }
}

internal sealed record FileDocument
{
    public required string ServerId { get; init; }

    public required string Path { get; init; }

    public required string Content { get; init; }
}

internal sealed record ProgramContentDocument
{
    public required ProgramDocument[] Programs { get; init; }
}

internal sealed record ProgramDocument
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Description { get; init; }

    public required string Tagline { get; init; }

    public required ProgramCategory Category { get; init; }

    public required decimal Price { get; init; }

    public required ProgramEffectDocument[] Effects { get; init; }
}

internal sealed record ProgramEffectDocument
{
    public required string Kind { get; init; }

    public ServerPort? Port { get; init; }

    public string? UnlockId { get; init; }
}
