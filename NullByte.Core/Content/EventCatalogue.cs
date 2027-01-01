using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Gameplay.Skills;
using System.Collections.Immutable;

namespace NullByte.Core.Content;

/// <summary>
/// Core-owned catalogue of rule-triggerable events, their filterable payload properties
/// and the accessors used to evaluate authored filters.
/// </summary>
public static class EventCatalogue
{
    private static readonly ImmutableArray<RuleFilterOperator> BooleanOperators =
        [RuleFilterOperator.Equals, RuleFilterOperator.NotEquals];

    private static readonly ImmutableArray<RuleFilterOperator> StringOperators =
        [RuleFilterOperator.Equals, RuleFilterOperator.NotEquals, RuleFilterOperator.In];

    private static readonly ImmutableArray<RuleFilterOperator> NumericOperators =
    [
        RuleFilterOperator.Equals,
        RuleFilterOperator.NotEquals,
        RuleFilterOperator.In,
        RuleFilterOperator.GreaterThan,
        RuleFilterOperator.GreaterThanOrEqual,
        RuleFilterOperator.LessThan,
        RuleFilterOperator.LessThanOrEqual
    ];

    private static readonly string[] ActivityTargetIds = ["study", "training", "companyWork", "factionWork", "crime"];
    private static readonly string[] ActivityModeIds = ["focused", "background"];
    private static readonly string[] ActivityStopReasonIds = ["stopped", "insufficientFunds", "completed"];
    private static readonly string[] ServerPortIds = ["ssh", "ftp", "smtp", "http", "sql"];
    private static readonly string[] HardwareOwnershipScopeIds = ["permanent", "run"];
    private static readonly string[] BotnetUpgradeKindIds = ["level", "ram", "cores"];
    private static readonly string[] LifetimeIds = ["run", "permanent"];

    private sealed record Descriptor(
        Type EventType,
        EventTypeDefinition Definition,
        ImmutableDictionary<string, Func<GameEvent, RuleFilterValue>> Accessors);

    private static readonly ImmutableArray<EventTypeDefinition> EventList;
    private static readonly ImmutableDictionary<string, Descriptor> ById;
    private static readonly ImmutableDictionary<Type, Descriptor> ByType;

    static EventCatalogue()
    {
        var descriptors = ImmutableArray.Create(
            Event<StatusInspected>(
                "StatusInspected",
                "Status inspected",
                "Emitted when the player inspects their status."),
            Event<ServersDiscovered>(
                "ServersDiscovered",
                "Servers discovered",
                "Emitted when scanning reveals one or more servers.",
                (IntProp("servers.length", "Server count", "Number of discovered servers reported by the event."),
                    e => Number(e.Servers.IsDefault ? 0 : e.Servers.Length))),
            Event<ServerConnected>(
                "ServerConnected",
                "Server connected",
                "Emitted when the player connects to a server.",
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname)),
                (StringProp("previousHostname", "Previous hostname"),
                    e => String(e.PreviousHostname))),
            Event<ServerPortOpened>(
                "ServerPortOpened",
                "Server port opened",
                "Emitted when a port is opened on a server.",
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname)),
                (EnumProp("port", "Port", ServerPortIds),
                    e => String(PortId(e.Port))),
                (IntProp("openedPorts", "Opened ports"),
                    e => Number(e.OpenedPorts)),
                (IntProp("requiredPorts", "Required ports"),
                    e => Number(e.RequiredPorts))),
            Event<RootAccessGranted>(
                "RootAccessGranted",
                "Root access granted",
                "Emitted when root access is granted on a server.",
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname))),
            Event<AnalyzeCompleted>(
                "AnalyzeCompleted",
                "Analysis completed",
                "Emitted when a server analysis operation completes.",
                (StringProp("hostname", "Hostname", "Hostname reported by the completed analysis."),
                    e => String(e.Result.Hostname)),
                (BoolProp("hasRootAccess", "Has root access"),
                    e => Boolean(e.Result.HasRootAccess)),
                (BoolProp("hasBackdoor", "Has backdoor"),
                    e => Boolean(e.Result.HasBackdoor)),
                (IntProp("requiredPorts", "Required ports"),
                    e => Number(e.Result.RequiredPorts)),
                (NumberProp("money", "Money"),
                    e => Number(e.Result.Money)),
                (NumberProp("maximumMoney", "Maximum money"),
                    e => Number(e.Result.MaximumMoney)),
                (NumberProp("security", "Security"),
                    e => Number((decimal)e.Result.Security)),
                (NumberProp("minimumSecurity", "Minimum security"),
                    e => Number((decimal)e.Result.MinimumSecurity)),
                (IntProp("requiredHackingLevel", "Required hacking level"),
                    e => Number(e.Result.RequiredHackingLevel)),
                (NumberProp("growthParameter", "Growth parameter"),
                    e => Number((decimal)e.Result.GrowthParameter)),
                (NumberProp("baseDifficulty", "Base difficulty"),
                    e => Number((decimal)e.Result.BaseDifficulty)),
                (NumberProp("ramGb", "RAM (GB)"),
                    e => Number((decimal)e.Result.RamGb))),
            Event<HackCompleted>(
                "HackCompleted",
                "Hack completed",
                "Emitted when a hack operation completes.",
                (BoolProp("succeeded", "Succeeded"),
                    e => Boolean(e.Succeeded)),
                (StringProp("targetHostname", "Target hostname"),
                    e => String(e.TargetHostname)),
                (NumberProp("moneyStolen", "Money stolen"),
                    e => Number(e.MoneyStolen)),
                (NumberProp("securityAfter", "Security after"),
                    e => Number((decimal)e.SecurityAfter)),
                (NumberProp("experienceGained", "Experience gained"),
                    e => Number((decimal)e.ExperienceGained))),
            Event<GrowCompleted>(
                "GrowCompleted",
                "Grow completed",
                "Emitted when a grow operation completes.",
                (StringProp("targetHostname", "Target hostname"),
                    e => String(e.TargetHostname)),
                (NumberProp("moneyGrown", "Money grown"),
                    e => Number(e.MoneyGrown)),
                (NumberProp("securityAfter", "Security after"),
                    e => Number((decimal)e.SecurityAfter)),
                (NumberProp("experienceGained", "Experience gained"),
                    e => Number((decimal)e.ExperienceGained))),
            Event<WeakenCompleted>(
                "WeakenCompleted",
                "Weaken completed",
                "Emitted when a weaken operation completes.",
                (StringProp("targetHostname", "Target hostname"),
                    e => String(e.TargetHostname)),
                (NumberProp("securityReduced", "Security reduced"),
                    e => Number((decimal)e.SecurityReduced)),
                (NumberProp("securityAfter", "Security after"),
                    e => Number((decimal)e.SecurityAfter)),
                (NumberProp("experienceGained", "Experience gained"),
                    e => Number((decimal)e.ExperienceGained))),
            Event<BackdoorCompleted>(
                "BackdoorCompleted",
                "Backdoor completed",
                "Emitted when a backdoor operation completes.",
                (StringProp("targetHostname", "Target hostname"),
                    e => String(e.TargetHostname))),
            Event<SleepCompleted>(
                "SleepCompleted",
                "Sleep completed",
                "Emitted when a timed sleep operation completes."),
            Event<SkillLevelGained>(
                "SkillLevelGained",
                "Skill level gained",
                "Emitted when any skill reaches a new level.",
                (EnumProp("skill", "Skill", [.. SkillIds.All]),
                    e => String(e.Skill)),
                (IntProp("previousLevel", "Previous level"),
                    e => Number(e.PreviousLevel)),
                (IntProp("newLevel", "New level"),
                    e => Number(e.NewLevel))),
            Event<OperationCanceled>(
                "OperationCanceled",
                "Operation canceled",
                "Emitted when an active operation is canceled.",
                (StringProp("type", "Operation type"),
                    e => String(e.Type)),
                (StringProp("targetHostname", "Target hostname"),
                    e => String(e.TargetHostname))),
            Event<WorkingDirectoryChanged>(
                "WorkingDirectoryChanged",
                "Working directory changed",
                "Emitted when the player's working directory changes.",
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname)),
                (StringProp("directory", "Directory"),
                    e => String(e.Directory))),
            Event<FileCreated>(
                "FileCreated",
                "File created",
                "Emitted when a file or directory is created.",
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname)),
                (StringProp("path", "Path"),
                    e => String(e.Path)),
                (BoolProp("isDirectory", "Is directory"),
                    e => Boolean(e.IsDirectory))),
            Event<FileModified>(
                "FileModified",
                "File modified",
                "Emitted when a file is modified.",
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname)),
                (StringProp("path", "Path"),
                    e => String(e.Path))),
            Event<FileDeleted>(
                "FileDeleted",
                "File deleted",
                "Emitted when a file or directory is deleted.",
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname)),
                (StringProp("path", "Path"),
                    e => String(e.Path)),
                (BoolProp("isDirectory", "Is directory"),
                    e => Boolean(e.IsDirectory))),
            Event<FileRead>(
                "FileRead",
                "File read",
                "Emitted when a file is read through the player-facing file command.",
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname)),
                (StringProp("path", "Path"),
                    e => String(e.Path))),
            Event<MoneyEarned>(
                "MoneyEarned",
                "Money earned",
                "Emitted when the player gains money.",
                (NumberProp("amount", "Amount"),
                    e => Number(e.Amount)),
                (NumberProp("balance", "Balance"),
                    e => Number(e.Balance)),
                (StringProp("reason", "Reason"),
                    e => String(e.Reason))),
            Event<ActivityStarted>(
                "ActivityStarted",
                "Activity started",
                "Emitted when a focused or background activity starts.",
                (EnumProp("target", "Target", ActivityTargetIds),
                    e => String(ActivityTargetId(e.Target))),
                (EnumProp("mode", "Mode", ActivityModeIds),
                    e => String(ActivityModeId(e.Mode)))),
            Event<ActivityStopped>(
                "ActivityStopped",
                "Activity stopped",
                "Emitted when an active activity stops.",
                (EnumProp("target", "Target", ActivityTargetIds),
                    e => String(ActivityTargetId(e.Target))),
                (EnumProp("reason", "Reason", ActivityStopReasonIds),
                    e => String(ActivityStopReasonId(e.Reason)))),
            Event<CrimeCompleted>(
                "CrimeCompleted",
                "Crime completed",
                "Emitted when a crime attempt completes.",
                (BoolProp("succeeded", "Succeeded"),
                    e => Boolean(e.Succeeded)),
                (StringProp("crimeId", "Crime ID"),
                    e => String(e.CrimeId)),
                (NumberProp("moneyAwarded", "Money awarded"),
                    e => Number(e.MoneyAwarded)),
                (NumberProp("experienceGained", "Experience gained", "Total experience awarded across all skills."),
                    e => Number(e.ExperienceGained is null ? 0m : (decimal)e.ExperienceGained.Values.Sum()))),
            Event<CompanyHired>(
                "CompanyHired",
                "Company hired",
                "Emitted when the player is hired by a company.",
                (StringProp("companyId", "Company ID"),
                    e => String(e.CompanyId)),
                (StringProp("careerId", "Career ID"),
                    e => String(e.CareerId)),
                (StringProp("rankId", "Rank ID"),
                    e => String(e.RankId))),
            Event<CompanyPromoted>(
                "CompanyPromoted",
                "Company promoted",
                "Emitted when the player is promoted at a company.",
                (StringProp("companyId", "Company ID"),
                    e => String(e.CompanyId)),
                (StringProp("careerId", "Career ID"),
                    e => String(e.CareerId)),
                (StringProp("previousRankId", "Previous rank ID"),
                    e => String(e.PreviousRankId)),
                (StringProp("newRankId", "New rank ID"),
                    e => String(e.NewRankId))),
            Event<HardwarePurchased>(
                "HardwarePurchased",
                "Hardware purchased",
                "Emitted when the player purchases a hardware item.",
                (StringProp("hardwareId", "Hardware ID"),
                    e => String(e.HardwareId)),
                (NumberProp("price", "Price"),
                    e => Number(e.Price)),
                (EnumProp("ownershipScope", "Ownership scope", HardwareOwnershipScopeIds),
                    e => String(HardwareOwnershipScopeId(e.OwnershipScope)))),
            Event<ScriptStarted>(
                "ScriptStarted",
                "Script started",
                "Emitted when a script process or source run starts.",
                (StringProp("filename", "Filename"),
                    e => String(e.Filename)),
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname)),
                (IntProp("threads", "Threads"),
                    e => Number(e.Threads)),
                (NumberProp("ramCost", "RAM cost"),
                    e => Number((decimal)e.RamCost))),
            Event<ScriptKillRequested>(
                "ScriptKillRequested",
                "Script kill requested",
                "Emitted when one or more script processes are asked to stop.",
                (IntProp("pids.length", "Process count", "Number of script processes asked to stop."),
                    e => Number(e.Pids.IsDefault ? 0 : e.Pids.Length))),
            Event<AugmentationPurchased>(
                "AugmentationPurchased",
                "Augmentation purchased",
                "Emitted when the player purchases an augmentation.",
                (StringProp("augmentationId", "Augmentation ID"),
                    e => String(e.AugmentationId)),
                (StringProp("factionId", "Faction ID"),
                    e => String(e.FactionId)),
                (NumberProp("price", "Price"),
                    e => Number(e.Price))),
            Event<AugmentationInstalled>(
                "AugmentationInstalled",
                "Augmentation installed",
                "Emitted when a queued augmentation is installed.",
                (StringProp("augmentationId", "Augmentation ID"),
                    e => String(e.AugmentationId)),
                (IntProp("level", "Level"),
                    e => Number(e.Level))),
            Event<PrestigeCompleted>(
                "PrestigeCompleted",
                "Prestige completed",
                "Emitted when installed augmentations trigger a prestige reset.",
                (IntProp("installCount", "Install count"),
                    e => Number(e.InstallCount))),
            Event<BotnetNodePurchased>(
                "BotnetNodePurchased",
                "Botnet node purchased",
                "Emitted when a botnet node is purchased.",
                (IntProp("nodeIndex", "Node index"),
                    e => Number(e.NodeIndex)),
                (NumberProp("cost", "Cost"),
                    e => Number(e.Cost))),
            Event<BotnetNodeUpgraded>(
                "BotnetNodeUpgraded",
                "Botnet node upgraded",
                "Emitted when a botnet node is upgraded.",
                (IntProp("nodeIndex", "Node index"),
                    e => Number(e.NodeIndex)),
                (EnumProp("kind", "Upgrade kind", BotnetUpgradeKindIds),
                    e => String(BotnetUpgradeKindId(e.Kind))),
                (NumberProp("cost", "Cost"),
                    e => Number(e.Cost))),
            Event<CloudServerPurchased>(
                "CloudServerPurchased",
                "Cloud server purchased",
                "Emitted when a cloud server is purchased.",
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname)),
                (IntProp("ramGb", "RAM (GB)"),
                    e => Number(e.RamGb)),
                (NumberProp("cost", "Cost"),
                    e => Number(e.Cost))),
            Event<CloudServerUpgraded>(
                "CloudServerUpgraded",
                "Cloud server upgraded",
                "Emitted when a cloud server is upgraded.",
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname)),
                (IntProp("previousRamGb", "Previous RAM (GB)"),
                    e => Number(e.PreviousRamGb)),
                (IntProp("ramGb", "RAM (GB)"),
                    e => Number(e.RamGb)),
                (NumberProp("cost", "Cost"),
                    e => Number(e.Cost))),
            Event<CloudServerRenamed>(
                "CloudServerRenamed",
                "Cloud server renamed",
                "Emitted when a cloud server is renamed.",
                (StringProp("hostname", "Hostname"),
                    e => String(e.Hostname)),
                (StringProp("previousHostname", "Previous hostname"),
                    e => String(e.PreviousHostname))),
            Event<FactionInvited>(
                "FactionInvited",
                "Faction invited",
                "Emitted when the player receives a faction invitation.",
                (StringProp("factionId", "Faction ID"),
                    e => String(e.FactionId))),
            Event<FactionJoined>(
                "FactionJoined",
                "Faction joined",
                "Emitted when the player joins a faction.",
                (StringProp("factionId", "Faction ID"),
                    e => String(e.FactionId))),
            Event<ProgramPurchased>(
                "ProgramPurchased",
                "Program purchased",
                "Emitted when the player purchases a program.",
                (StringProp("programId", "Program ID"),
                    e => String(e.ProgramId)),
                (NumberProp("price", "Price"),
                    e => Number(e.Price))),
            Event<NarrativeEntryAdded>(
                "NarrativeEntryAdded",
                "Narrative entry added",
                "Emitted when a narrative journal entry is appended.",
                (IntProp("entryId", "Entry ID"),
                    e => Number(e.EntryId)),
                (StringProp("definitionId", "Definition ID"),
                    e => String(e.DefinitionId)),
                (StringProp("text", "Text"),
                    e => String(e.Text)),
                (EnumProp("lifetime", "Lifetime", LifetimeIds),
                    e => String(LifetimeId(e.Lifetime)))),
            Event<UnlockGranted>(
                "UnlockGranted",
                "Unlock granted",
                "Emitted when a gameplay unlock is newly granted.",
                (StringProp("unlockId", "Unlock ID"),
                    e => String(e.UnlockId)),
                (EnumProp("lifetime", "Lifetime", LifetimeIds),
                    e => String(LifetimeId(e.Lifetime)))),
            Event<DiscoveryRecorded>(
                "DiscoveryRecorded",
                "Discovery recorded",
                "Emitted when a discovery is recorded for the first time.",
                (StringProp("discoveryId", "Discovery ID"),
                    e => String(e.DiscoveryId))),
            Event<DialogueSceneQueued>(
                "DialogueSceneQueued",
                "Dialogue scene queued",
                "Emitted when a dialogue scene becomes pending.",
                (StringProp("entryId", "Entry ID"),
                    e => String(e.EntryId))),
            Event<DialogueEntryCompleted>(
                "DialogueEntryCompleted",
                "Dialogue entry completed",
                "Emitted when a dialogue entry is completed.",
                (StringProp("entryId", "Entry ID"),
                    e => String(e.EntryId))),
            Event<RuleApplied>(
                "RuleApplied",
                "Rule applied",
                "Emitted when an event rule applies.",
                (StringProp("ruleId", "Rule ID"),
                    e => String(e.RuleId)),
                (EnumProp("lifetime", "Lifetime", LifetimeIds),
                    e => String(LifetimeId(e.Lifetime)))))
            .ToImmutableArray();

        EventList = descriptors.Select(descriptor => descriptor.Definition).ToImmutableArray();
        ById = descriptors.ToImmutableDictionary(
            descriptor => descriptor.Definition.Id,
            StringComparer.Ordinal);
        ByType = descriptors.ToImmutableDictionary(descriptor => descriptor.EventType);
    }

    public static ImmutableArray<EventTypeDefinition> Events => EventList;

    public static EventTypeDefinition? FindEvent(string? id) =>
        id is not null && ById.TryGetValue(id, out var descriptor)
            ? descriptor.Definition
            : null;

    public static bool TryGetEvent(string? id, out EventTypeDefinition definition)
    {
        if (id is not null && ById.TryGetValue(id, out var descriptor))
        {
            definition = descriptor.Definition;
            return true;
        }

        definition = null!;
        return false;
    }

    internal static bool TryGetEventId(GameEvent gameEvent, out string eventId)
    {
        if (ByType.TryGetValue(gameEvent.GetType(), out var descriptor))
        {
            eventId = descriptor.Definition.Id;
            return true;
        }

        eventId = string.Empty;
        return false;
    }

    internal static bool TryReadProperty(
        GameEvent gameEvent,
        string eventId,
        string property,
        out RuleFilterValue value)
    {
        if (ById.TryGetValue(eventId, out var descriptor) &&
            descriptor.EventType == gameEvent.GetType() &&
            descriptor.Accessors.TryGetValue(property, out var accessor))
        {
            value = accessor(gameEvent);
            return true;
        }

        value = null!;
        return false;
    }

    private static Descriptor Event<TEvent>(
        string id,
        string displayName,
        string description,
        params (EventPropertyDefinition Property, Func<TEvent, RuleFilterValue> Read)[] properties)
        where TEvent : GameEvent
    {
        var accessors = ImmutableDictionary.CreateBuilder<string, Func<GameEvent, RuleFilterValue>>(
            StringComparer.Ordinal);
        var definitions = ImmutableArray.CreateBuilder<EventPropertyDefinition>(properties.Length);
        foreach (var (property, read) in properties)
        {
            accessors.Add(property.Name, gameEvent => read((TEvent)gameEvent));
            definitions.Add(property);
        }

        return new Descriptor(
            typeof(TEvent),
            new EventTypeDefinition(id, displayName, description, definitions.ToImmutable()),
            accessors.ToImmutable());
    }

    private static EventPropertyDefinition BoolProp(
        string name,
        string displayName,
        string? description = null) =>
        new(
            name,
            displayName,
            description ?? DefaultDescription(displayName),
            RuleFieldType.Boolean,
            BooleanOperators,
            IsRequired: true,
            AllowsStringComparison: false,
            RuleStringComparison.Ordinal);

    private static EventPropertyDefinition StringProp(
        string name,
        string displayName,
        string? description = null) =>
        new(
            name,
            displayName,
            description ?? DefaultDescription(displayName),
            RuleFieldType.String,
            StringOperators,
            IsRequired: true,
            AllowsStringComparison: true,
            RuleStringComparison.Ordinal);

    private static EventPropertyDefinition EnumProp(
        string name,
        string displayName,
        string[] allowedValues,
        string? description = null) =>
        new(
            name,
            displayName,
            description ?? DefaultDescription(displayName),
            RuleFieldType.String,
            StringOperators,
            IsRequired: true,
            AllowsStringComparison: true,
            RuleStringComparison.Ordinal,
            [.. allowedValues]);

    private static EventPropertyDefinition IntProp(
        string name,
        string displayName,
        string? description = null) =>
        new(
            name,
            displayName,
            description ?? DefaultDescription(displayName),
            RuleFieldType.Integer,
            NumericOperators,
            IsRequired: true,
            AllowsStringComparison: false,
            RuleStringComparison.Ordinal);

    private static EventPropertyDefinition NumberProp(
        string name,
        string displayName,
        string? description = null) =>
        new(
            name,
            displayName,
            description ?? DefaultDescription(displayName),
            RuleFieldType.Number,
            NumericOperators,
            IsRequired: true,
            AllowsStringComparison: false,
            RuleStringComparison.Ordinal);

    private static string DefaultDescription(string displayName) =>
        $"The {char.ToLowerInvariant(displayName[0])}{displayName[1..]} reported by the event.";

    private static RuleFilterValue Boolean(bool value) => new RuleBooleanFilterValue(value);

    private static RuleFilterValue Number(int value) => new RuleNumberFilterValue(value);

    private static RuleFilterValue Number(long value) => new RuleNumberFilterValue(value);

    private static RuleFilterValue Number(decimal value) => new RuleNumberFilterValue(value);

    private static RuleFilterValue String(string value) => new RuleStringFilterValue(value);

    private static string ActivityTargetId(ActivityTarget target) => target switch
    {
        ActivityTarget.Study => "study",
        ActivityTarget.Training => "training",
        ActivityTarget.CompanyWork => "companyWork",
        ActivityTarget.FactionWork => "factionWork",
        ActivityTarget.Crime => "crime",
        _ => string.Empty
    };

    private static string ActivityModeId(ActivityMode mode) => mode switch
    {
        ActivityMode.Focused => "focused",
        ActivityMode.Background => "background",
        _ => string.Empty
    };

    private static string ActivityStopReasonId(ActivityStopReason reason) => reason switch
    {
        ActivityStopReason.Stopped => "stopped",
        ActivityStopReason.InsufficientFunds => "insufficientFunds",
        ActivityStopReason.Completed => "completed",
        _ => string.Empty
    };

    private static string PortId(ServerPort port) => port switch
    {
        ServerPort.Ssh => "ssh",
        ServerPort.Ftp => "ftp",
        ServerPort.Smtp => "smtp",
        ServerPort.Http => "http",
        ServerPort.Sql => "sql",
        _ => string.Empty
    };

    private static string HardwareOwnershipScopeId(HardwareOwnershipScope scope) => scope switch
    {
        HardwareOwnershipScope.Permanent => "permanent",
        HardwareOwnershipScope.Run => "run",
        _ => string.Empty
    };

    private static string BotnetUpgradeKindId(BotnetUpgradeKind kind) => kind switch
    {
        BotnetUpgradeKind.Level => "level",
        BotnetUpgradeKind.Ram => "ram",
        BotnetUpgradeKind.Cores => "cores",
        _ => string.Empty
    };

    private static string LifetimeId(Lifetime lifetime) => lifetime switch
    {
        Lifetime.Run => "run",
        Lifetime.Permanent => "permanent",
        _ => string.Empty
    };
}
