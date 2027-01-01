using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Programs;
using EventRuleEffect = NullByte.Core.Gameplay.EventRules.RuleEffect;
using System.Collections.Immutable;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NullByte.Presentation.Content;

/// <summary>
/// Loads the authored JSON content pack declared by its manifest and validates it
/// into the immutable Core setup used by fresh runs and save restoration.
/// </summary>
public sealed class ContentLoader
{
    public const int CurrentFormatVersion = 5;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    private static readonly Dictionary<string, AugmentationModifier> AugmentationModifierNames =
        Enum.GetValues<AugmentationModifier>()
            .ToDictionary(
                modifier => JsonNamingPolicy.CamelCase.ConvertName(modifier.ToString()),
                modifier => modifier,
                StringComparer.Ordinal);

    public static string DefaultDirectory => Path.Combine(AppContext.BaseDirectory, "Content");

    public GameSetup LoadDefault() => Load(DefaultDirectory);

    private static readonly string MemoryRoot = Path.GetFullPath(
        Path.Combine(Path.GetTempPath(), "nullbyte-content-root"));

    public GameSetup Load(string contentDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentDirectory);

        var root = Path.GetFullPath(contentDirectory);
        if (!Directory.Exists(root))
            throw new ContentLoadException($"Content directory '{root}' was not found.");

        var manifestPath = Path.Combine(root, "manifest.json");
        if (!File.Exists(manifestPath))
            throw new ContentLoadException($"Content manifest '{manifestPath}' was not found.", "manifest.json");

        var manifest = ReadJson<ContentManifest>(ReadTextFile(manifestPath, "manifest.json"), "manifest.json");
        ValidateFormatVersion(manifest);

        return LoadPack(manifest, (relativePath, section) =>
        {
            var file = ResolveFile(root, relativePath, section);
            return (file.RelativePath, ReadTextFile(file.FullPath, file.RelativePath));
        });
    }

    /// <summary>
    /// Loads a content pack from in-memory JSON files keyed by content-relative path.
    /// Used by the content editor to validate edited documents through the same Core boundary.
    /// </summary>
    public GameSetup LoadDocuments(IReadOnlyDictionary<string, string> documents)
    {
        ArgumentNullException.ThrowIfNull(documents);

        var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in documents)
        {
            ArgumentNullException.ThrowIfNull(pair.Value);
            var key = NormalizeMemoryKey(pair.Key);
            if (!normalized.TryAdd(key, pair.Value))
                throw new ArgumentException($"Duplicate content document '{pair.Key}'.", nameof(documents));
        }

        if (!normalized.TryGetValue("manifest.json", out var manifestJson))
            throw new ContentLoadException("Content manifest 'manifest.json' was not found.", "manifest.json");

        var manifest = ReadJson<ContentManifest>(manifestJson, "manifest.json");
        ValidateFormatVersion(manifest);

        return LoadPack(manifest, (relativePath, section) =>
        {
            var resolvedKey = ResolveMemoryFile(relativePath, section);
            if (!normalized.TryGetValue(resolvedKey, out var json))
            {
                throw new ContentLoadException(
                    $"Content file '{relativePath}' for section '{section}' was not found.",
                    relativePath);
            }
            return (resolvedKey, json);
        });
    }

    private static void ValidateFormatVersion(ContentManifest manifest)
    {
        if (manifest.FormatVersion != CurrentFormatVersion)
        {
            throw new ContentLoadException(
                $"Unsupported content format version {manifest.FormatVersion}; expected {CurrentFormatVersion}.",
                "manifest.json");
        }
    }

    private static GameSetup LoadPack(
        ContentManifest manifest,
        Func<string?, string, (string RelativePath, string Json)> readSection)
    {
        var narrativeFile = readSection(manifest.Narrative, "narrative");
        var activitiesFile = readSection(manifest.Activities, "activities");
        var factionsFile = readSection(manifest.Factions, "factions");
        var augmentationsFile = readSection(manifest.Augmentations, "augmentations");
        var hardwareFile = readSection(manifest.Hardware, "hardware");
        var balanceFile = readSection(manifest.Balance, "balance");
        var networkFile = readSection(manifest.Network, "network");
        var programsFile = readSection(manifest.Programs, "programs");

        string? eventRulesFile = null;
        ImmutableArray<EventRuleDefinition> rules;
        if (manifest.EventRules is not null)
        {
            var rulesSection = readSection(manifest.EventRules, "eventRules");
            eventRulesFile = rulesSection.RelativePath;
            var eventRules = ReadJson<EventRuleContentDocument>(rulesSection.Json, rulesSection.RelativePath);
            rules = MapEventRules(eventRules, rulesSection.RelativePath);
        }
        else
        {
            rules = NullByte.Core.Gameplay.EventRules.EventRules.All;
        }

        var narrative = ReadJson<NarrativeContentDocument>(narrativeFile.Json, narrativeFile.RelativePath);
        var activities = ReadJson<ActivityContentDocument>(activitiesFile.Json, activitiesFile.RelativePath);
        var content = new GameContent
        {
            NarrativeEntries = MapNarrative(narrative, narrativeFile.RelativePath),
            Discoveries = MapDiscoveries(narrative, narrativeFile.RelativePath),
            Dialogues = MapDialogues(narrative, narrativeFile.RelativePath),
            Unlocks = MapUnlocks(narrative, narrativeFile.RelativePath),
            JournalGuideEntries = MapJournalGuideEntries(narrative, narrativeFile.RelativePath),
            Facilities = MapFacilities(activities, activitiesFile.RelativePath),
            Courses = MapCourses(activities, activitiesFile.RelativePath),
            Companies = MapCompanies(activities, activitiesFile.RelativePath),
            Crimes = MapCrimes(activities, activitiesFile.RelativePath),
            Factions = MapFactions(ReadJson<FactionContentDocument>(factionsFile.Json, factionsFile.RelativePath), factionsFile.RelativePath),
            Augmentations = MapAugmentations(ReadJson<AugmentationContentDocument>(augmentationsFile.Json, augmentationsFile.RelativePath), augmentationsFile.RelativePath),
            Hardware = MapHardware(ReadJson<HardwareContentDocument>(hardwareFile.Json, hardwareFile.RelativePath), hardwareFile.RelativePath),
            Programs = MapPrograms(ReadJson<ProgramContentDocument>(programsFile.Json, programsFile.RelativePath), programsFile.RelativePath),
            Rules = rules
        };
        var balance = MapBalance(ReadJson<BalanceDocument>(balanceFile.Json, balanceFile.RelativePath));
        var network = ReadJson<NetworkContentDocument>(networkFile.Json, networkFile.RelativePath);
        var setup = new GameSetup
        {
            Servers = MapServers(network.Servers, networkFile.RelativePath),
            Connections = MapConnections(network.Connections, networkFile.RelativePath),
            Files = MapFiles(network.Files, networkFile.RelativePath),
            HomeServerId = MapServerId(network.HomeServerId, networkFile.RelativePath, "homeServerId"),
            Balance = balance,
            Content = content
        };

        try
        {
            setup.Validate();
        }
        catch (ArgumentException exception)
        {
            var sourceFile = eventRulesFile is not null &&
                (exception.Message.Contains("Rule '", StringComparison.Ordinal) ||
                 exception.Message.StartsWith("Duplicate rule ID", StringComparison.Ordinal))
                    ? eventRulesFile
                    : null;
            throw new ContentLoadException($"Content validation failed: {exception.Message}", exception, sourceFile);
        }

        return setup;
    }

    private static string ReadTextFile(string fullPath, string relativePath)
    {
        try
        {
            return File.ReadAllText(fullPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new ContentLoadException(
                $"Invalid content file '{relativePath}': {exception.Message}",
                exception,
                relativePath);
        }
    }

    private static T ReadJson<T>(string json, string relativePath)
        where T : class
    {
        try
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ContentLoadException($"Content file '{relativePath}' is empty.", relativePath);
            return JsonSerializer.Deserialize<T>(json, JsonOptions)
                ?? throw new ContentLoadException($"Content file '{relativePath}' is empty.", relativePath);
        }
        catch (ContentLoadException)
        {
            throw;
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new ContentLoadException(
                $"Invalid content file '{relativePath}': {exception.Message}",
                exception,
                relativePath);
        }
    }

    private static (string FullPath, string RelativePath) ResolveFile(string root, string? relativePath, string section)
    {
        var resolved = ResolveRelativePath(root, relativePath, section);
        if (!File.Exists(resolved.FullPath))
        {
            throw new ContentLoadException(
                $"Content file '{relativePath}' for section '{section}' was not found.",
                relativePath);
        }
        return resolved;
    }

    private static (string FullPath, string RelativePath) ResolveRelativePath(
        string root,
        string? relativePath,
        string section)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            throw new ContentLoadException(
                $"Manifest section '{section}' requires a relative file path.",
                "manifest.json");
        }
        if (Path.IsPathRooted(relativePath))
        {
            throw new ContentLoadException(
                $"Manifest section '{section}' path '{relativePath}' must be relative.",
                "manifest.json");
        }

        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        var normalizedRelative = Path.GetRelativePath(root, fullPath);
        if (normalizedRelative == "." ||
            normalizedRelative == ".." ||
            normalizedRelative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            Path.IsPathRooted(normalizedRelative))
        {
            throw new ContentLoadException(
                $"Manifest section '{section}' path '{relativePath}' escapes the content directory.",
                "manifest.json");
        }

        return (fullPath, normalizedRelative);
    }

    private static string NormalizeMemoryKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (Path.IsPathRooted(key))
            throw new ArgumentException($"Document key '{key}' must be relative.", nameof(key));

        var fullPath = Path.GetFullPath(Path.Combine(MemoryRoot, key));
        var relative = Path.GetRelativePath(MemoryRoot, fullPath);
        if (relative == "." ||
            relative == ".." ||
            relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            Path.IsPathRooted(relative))
        {
            throw new ArgumentException($"Document key '{key}' escapes the content directory.", nameof(key));
        }

        return NormalizeSeparators(relative);
    }

    private static string ResolveMemoryFile(string? relativePath, string section)
    {
        var resolved = ResolveRelativePath(MemoryRoot, relativePath, section);
        return NormalizeSeparators(resolved.RelativePath);
    }

    private static string NormalizeSeparators(string path) => path.Replace('\\', '/');

    private static ImmutableArray<NarrativeEntryDefinition> MapNarrative(NarrativeContentDocument document, string file)
    {
        var entries = RequireCollection(document.Entries, file, "entries");
        return entries
            .Select(entry => new NarrativeEntryDefinition(
                RequireString(entry?.Id, file, "entries[].id"),
                RequireString(entry?.TextTemplate, file, "entries[].textTemplate")))
            .ToImmutableArray();
    }

    private static ImmutableArray<DiscoveryDefinition> MapDiscoveries(NarrativeContentDocument document, string file)
    {
        var discoveries = RequireCollection(document.Discoveries, file, "discoveries");
        return discoveries
            .Select(discovery =>
            {
                if (discovery is null)
                    throw Invalid(file, "discoveries cannot contain null entries.");
                return new DiscoveryDefinition(
                    RequireString(discovery.Id, file, "discoveries[].id"),
                    RequireString(discovery.TextTemplate, file, "discoveries[].textTemplate"),
                    RequireString(discovery.Hostname, file, "discoveries[].hostname"),
                    RequireString(discovery.Path, file, "discoveries[].path"),
                    discovery.Classification);
            })
            .ToImmutableArray();
    }

    private static ImmutableArray<DialogueEntryDefinition> MapDialogues(NarrativeContentDocument document, string file)
    {
        var dialogues = RequireCollection(document.Dialogues, file, "dialogues");
        return dialogues
            .Select(entry =>
            {
                if (entry is null)
                    throw Invalid(file, "dialogues cannot contain null entries.");
                var nodes = RequireCollection(entry.Nodes, file, "dialogues[].nodes")
                    .Select(node =>
                    {
                        if (node is null)
                            throw Invalid(file, "dialogues[].nodes cannot contain null entries.");
                        var replies = RequireCollection(node.Replies, file, "dialogues[].nodes[].replies")
                            .Select(reply =>
                            {
                                if (reply is null)
                                    throw Invalid(file, "dialogues[].nodes[].replies cannot contain null entries.");
                                return new DialogueReplyDefinition(
                                    RequireString(reply.Id, file, "dialogues[].nodes[].replies[].id"),
                                    RequireString(reply.Text, file, "dialogues[].nodes[].replies[].text"),
                                    reply.NextNodeId);
                            })
                            .ToImmutableArray();
                        var additions = RequireCollection(node.Additions, file, "dialogues[].nodes[].additions")
                            .Select(addition =>
                            {
                                if (addition is null)
                                    throw Invalid(file, "dialogues[].nodes[].additions cannot contain null entries.");
                                return new DialogueAdditionDefinition(
                                    RequireString(addition.Id, file, "dialogues[].nodes[].additions[].id"),
                                    RequireString(addition.Text, file, "dialogues[].nodes[].additions[].text"),
                                    MapCondition(
                                        addition.Condition ?? throw Invalid(file, "'dialogues[].nodes[].additions[].condition' is required."),
                                        file,
                                        "dialogues[].nodes[].additions[].condition"));
                            })
                            .ToImmutableArray();
                        return new DialogueNodeDefinition(
                            RequireString(node.Id, file, "dialogues[].nodes[].id"),
                            RequireString(node.Text, file, "dialogues[].nodes[].text"),
                            replies,
                            additions);
                    })
                    .ToImmutableArray();
                return new DialogueEntryDefinition(
                    RequireString(entry.Id, file, "dialogues[].id"),
                    RequireString(entry.Title, file, "dialogues[].title"),
                    RequireString(entry.RootNodeId, file, "dialogues[].rootNodeId"),
                    nodes,
                    entry.Kind,
                    RequireString(entry.Act, file, "dialogues[].act"),
                    RequireString(entry.Category, file, "dialogues[].category"),
                    entry.Requirements is null
                        ? null
                        : MapCondition(entry.Requirements, file, "dialogues[].requirements"),
                    entry.PendingNotice);
            })
            .ToImmutableArray();
    }

    private static NarrativeCondition MapCondition(ConditionDocument condition, string file, string field)
    {
        var type = RequireString(condition.Type, file, $"{field}.type");
        switch (type)
        {
            case "allOf":
                RejectConditionFields(condition, file, field, allowConditions: true);
                return new AllOfCondition(
                    RequireCollection(condition.Conditions, file, $"{field}.conditions")
                        .Select(child => MapCondition(
                            child ?? throw Invalid(file, $"'{field}.conditions' cannot contain null entries."),
                            file,
                            $"{field}.conditions[]"))
                        .ToImmutableArray());
            case "anyOf":
                RejectConditionFields(condition, file, field, allowConditions: true);
                return new AnyOfCondition(
                    RequireCollection(condition.Conditions, file, $"{field}.conditions")
                        .Select(child => MapCondition(
                            child ?? throw Invalid(file, $"'{field}.conditions' cannot contain null entries."),
                            file,
                            $"{field}.conditions[]"))
                        .ToImmutableArray());
            case "not":
                RejectConditionFields(condition, file, field, allowCondition: true);
                return new NotCondition(
                    MapCondition(
                        condition.Condition ?? throw Invalid(file, $"'{field}.condition' is required."),
                        file,
                        $"{field}.condition"));
            case "milestoneCompleted":
                RejectConditionFields(condition, file, field, allowMilestone: true);
                return new MilestoneCompletedCondition(
                    RequireString(condition.MilestoneId, file, $"{field}.milestoneId"));
            case "dialogueEntryCompleted":
                RejectConditionFields(condition, file, field, allowEntry: true);
                return new DialogueEntryCompletedCondition(
                    RequireString(condition.EntryId, file, $"{field}.entryId"));
            case "dialogueChoiceRecorded":
                RejectConditionFields(condition, file, field, allowEntry: true, allowReply: true);
                return new DialogueChoiceRecordedCondition(
                    RequireString(condition.EntryId, file, $"{field}.entryId"),
                    RequireString(condition.ReplyId, file, $"{field}.replyId"));
            case "discoveryRead":
                RejectConditionFields(condition, file, field, allowDiscovery: true);
                return new DiscoveryReadCondition(
                    RequireString(condition.DiscoveryId, file, $"{field}.discoveryId"));
            case "capabilityAvailable":
                RejectConditionFields(condition, file, field, allowCapability: true);
                return new CapabilityAvailableCondition(
                    RequireString(condition.CapabilityId, file, $"{field}.capabilityId"));
            case "programOwned":
                RejectConditionFields(condition, file, field, allowProgram: true);
                return new ProgramOwnedCondition(
                    RequireString(condition.ProgramId, file, $"{field}.programId"));
            case "factionInvitationEligible":
                RejectConditionFields(condition, file, field);
                return new FactionInvitationEligibleCondition();
            default:
                throw Invalid(file, $"Unknown condition type '{type}' at '{field}'.");
        }
    }

    private static ImmutableArray<EventRuleDefinition> MapEventRules(
        EventRuleContentDocument document,
        string file)
    {
        var rules = RequireCollection(document.Rules, file, "rules");
        var mapped = ImmutableArray.CreateBuilder<EventRuleDefinition>(rules.Length);
        for (var index = 0; index < rules.Length; index++)
        {
            var rule = rules[index];
            var field = $"rules[{index}]";
            if (rule is null)
                throw Invalid(file, $"'{field}' cannot be null.");
            var id = RequireString(rule.Id, file, $"{field}.id");
            var triggers = MapRuleTrigger(rule.Trigger, file, $"{field}.trigger", id);
            var requirements = rule.Requirements is null
                ? null
                : MapCondition(rule.Requirements, file, $"{field}.requirements");
            var effects = MapRuleEffects(rule.Effects, file, $"{field}.effects");
            mapped.Add(new EventRuleDefinition(
                id,
                rule.Milestone,
                triggers,
                requirements,
                effects,
                rule.Lifetime,
                rule.Repeatable,
                rule.TutorialOnly));
        }

        return mapped.MoveToImmutable();
    }

    private static ImmutableArray<EventTriggerDefinition> MapRuleTrigger(
        EventRuleTriggerDocument? trigger,
        string file,
        string field,
        string ruleId)
    {
        if (trigger is null)
            throw Invalid(file, $"'{field}' is required for rule '{ruleId}'.");
        var events = RequireCollection(trigger.Events, file, $"{field}.events");
        if (events.Length == 0)
            throw Invalid(file, $"Rule '{ruleId}' requires at least one event in '{field}.events'.");
        var mapped = ImmutableArray.CreateBuilder<EventTriggerDefinition>(events.Length);
        for (var index = 0; index < events.Length; index++)
        {
            var triggerEvent = events[index];
            var eventField = $"{field}.events[{index}]";
            if (triggerEvent is null)
                throw Invalid(file, $"'{eventField}' cannot be null for rule '{ruleId}'.");
            var eventId = RequireString(triggerEvent.Event, file, $"{eventField}.event");
            var filters = ImmutableArray<EventFilterDefinition>.Empty;
            if (triggerEvent.Filters is not null)
            {
                var filterBuilder = ImmutableArray.CreateBuilder<EventFilterDefinition>(triggerEvent.Filters.Length);
                for (var filterIndex = 0; filterIndex < triggerEvent.Filters.Length; filterIndex++)
                {
                    var filter = triggerEvent.Filters[filterIndex];
                    if (filter is null)
                    {
                        throw Invalid(
                            file,
                            $"'{eventField}.filters[{filterIndex}]' cannot be null for rule '{ruleId}'.");
                    }
                    filterBuilder.Add(MapRuleFilter(
                        filter,
                        file,
                        $"{eventField}.filters[{filterIndex}]"));
                }
                filters = filterBuilder.MoveToImmutable();
            }
            mapped.Add(new EventTriggerDefinition(eventId, filters));
        }

        return mapped.MoveToImmutable();
    }

    private static EventFilterDefinition MapRuleFilter(
        EventRuleFilterDocument filter,
        string file,
        string field)
    {
        var property = RequireString(filter.Property, file, $"{field}.property");
        var operatorText = RequireString(filter.Operator, file, $"{field}.operator");
        var @operator = operatorText switch
        {
            "equals" => RuleFilterOperator.Equals,
            "notEquals" => RuleFilterOperator.NotEquals,
            "in" => RuleFilterOperator.In,
            "greaterThan" => RuleFilterOperator.GreaterThan,
            "greaterThanOrEqual" => RuleFilterOperator.GreaterThanOrEqual,
            "lessThan" => RuleFilterOperator.LessThan,
            "lessThanOrEqual" => RuleFilterOperator.LessThanOrEqual,
            _ => throw Invalid(file, $"Unknown filter operator '{operatorText}' at '{field}.operator'.")
        };
        RuleStringComparison? comparison = null;
        if (filter.Comparison is not null)
        {
            comparison = filter.Comparison switch
            {
                "ordinal" => RuleStringComparison.Ordinal,
                "ordinalIgnoreCase" => RuleStringComparison.OrdinalIgnoreCase,
                _ => throw Invalid(file, $"Unknown string comparison '{filter.Comparison}' at '{field}.comparison'.")
            };
        }

        if (@operator == RuleFilterOperator.In)
        {
            if (filter.Value is not null)
                throw Invalid(file, $"'{field}' uses 'value' with operator 'in'; use 'values'.");
            if (filter.Values is not { } values || values.ValueKind != JsonValueKind.Array)
                throw Invalid(file, $"'{field}.values' must be a non-empty array for operator 'in'.");
            var parsed = ImmutableArray.CreateBuilder<RuleFilterValue>();
            var valueIndex = 0;
            foreach (var item in values.EnumerateArray())
            {
                parsed.Add(MapRuleFilterValue(item, file, $"{field}.values[{valueIndex}]"));
                valueIndex++;
            }
            if (parsed.Count == 0)
                throw Invalid(file, $"'{field}.values' must contain at least one value.");
            return new EventFilterDefinition(
                property,
                @operator,
                Value: null,
                parsed.ToImmutable(),
                comparison);
        }

        if (filter.Values is not null)
            throw Invalid(file, $"'{field}' uses 'values' with operator '{operatorText}'; use 'value'.");
        if (filter.Value is null)
            throw Invalid(file, $"'{field}.value' is required for operator '{operatorText}'.");
        return new EventFilterDefinition(
            property,
            @operator,
            MapRuleFilterValue(filter.Value.Value, file, $"{field}.value"),
            Values: default,
            comparison);
    }

    private static RuleFilterValue MapRuleFilterValue(JsonElement element, string file, string field) =>
        element.ValueKind switch
        {
            JsonValueKind.True => new RuleBooleanFilterValue(true),
            JsonValueKind.False => new RuleBooleanFilterValue(false),
            JsonValueKind.String => new RuleStringFilterValue(element.GetString() ?? string.Empty),
            JsonValueKind.Number when element.TryGetDecimal(out var number) => new RuleNumberFilterValue(number),
            JsonValueKind.Number => throw Invalid(file, $"'{field}' must be a finite decimal number."),
            _ => throw Invalid(file, $"'{field}' must be a boolean, string, or number.")
        };

    private static ImmutableArray<EventRuleEffect> MapRuleEffects(
        RuleEffectDocument[]? effects,
        string file,
        string field)
    {
        var entries = RequireCollection(effects, file, field);
        var mapped = ImmutableArray.CreateBuilder<EventRuleEffect>(entries.Length);
        for (var index = 0; index < entries.Length; index++)
        {
            var effect = entries[index];
            var effectField = $"{field}[{index}]";
            if (effect is null)
                throw Invalid(file, $"'{effectField}' cannot be null.");
            mapped.Add(MapRuleEffect(effect, file, effectField));
        }
        return mapped.MoveToImmutable();
    }

    private static EventRuleEffect MapRuleEffect(RuleEffectDocument effect, string file, string field)
    {
        var type = RequireString(effect.Type, file, $"{field}.type");
        switch (type)
        {
            case "grantUnlock":
                RejectRuleEffectFields(effect, file, field, allowUnlockId: true);
                return new NullByte.Core.Gameplay.EventRules.GrantUnlockEffect(
                    RequireString(effect.UnlockId, file, $"{field}.unlockId"));
            case "logEntry":
                RejectRuleEffectFields(effect, file, field, allowEntryId: true);
                return new NullByte.Core.Gameplay.EventRules.LogEntryEffect(
                    RequireString(effect.EntryId, file, $"{field}.entryId"));
            case "recordDiscovery":
                RejectRuleEffectFields(effect, file, field, allowDiscoveryId: true);
                return new NullByte.Core.Gameplay.EventRules.RecordDiscoveryEffect(
                    RequireString(effect.DiscoveryId, file, $"{field}.discoveryId"));
            case "queueDialogueScene":
                RejectRuleEffectFields(effect, file, field, allowEntryId: true);
                return new NullByte.Core.Gameplay.EventRules.QueueDialogueSceneEffect(
                    RequireString(effect.EntryId, file, $"{field}.entryId"));
            case "evaluateFactionInvitations":
                RejectRuleEffectFields(effect, file, field);
                return new NullByte.Core.Gameplay.EventRules.EvaluateFactionInvitationsEffect();
            default:
                throw Invalid(file, $"Unknown rule effect type '{type}' at '{field}.type'.");
        }
    }

    private static void RejectRuleEffectFields(
        RuleEffectDocument effect,
        string file,
        string field,
        bool allowUnlockId = false,
        bool allowEntryId = false,
        bool allowDiscoveryId = false)
    {
        if (!allowUnlockId && effect.UnlockId is not null)
            throw Invalid(file, $"Unexpected 'unlockId' at '{field}'.");
        if (!allowEntryId && effect.EntryId is not null)
            throw Invalid(file, $"Unexpected 'entryId' at '{field}'.");
        if (!allowDiscoveryId && effect.DiscoveryId is not null)
            throw Invalid(file, $"Unexpected 'discoveryId' at '{field}'.");
    }

    private static void RejectConditionFields(
        ConditionDocument condition,
        string file,
        string field,
        bool allowConditions = false,
        bool allowCondition = false,
        bool allowMilestone = false,
        bool allowEntry = false,
        bool allowReply = false,
        bool allowDiscovery = false,
        bool allowCapability = false,
        bool allowProgram = false)
    {
        if (!allowConditions && condition.Conditions is not null)
            throw Invalid(file, $"Unexpected 'conditions' at '{field}'.");
        if (!allowCondition && condition.Condition is not null)
            throw Invalid(file, $"Unexpected 'condition' at '{field}'.");
        if (!allowMilestone && condition.MilestoneId is not null)
            throw Invalid(file, $"Unexpected 'milestoneId' at '{field}'.");
        if (!allowEntry && condition.EntryId is not null)
            throw Invalid(file, $"Unexpected 'entryId' at '{field}'.");
        if (!allowReply && condition.ReplyId is not null)
            throw Invalid(file, $"Unexpected 'replyId' at '{field}'.");
        if (!allowDiscovery && condition.DiscoveryId is not null)
            throw Invalid(file, $"Unexpected 'discoveryId' at '{field}'.");
        if (!allowCapability && condition.CapabilityId is not null)
            throw Invalid(file, $"Unexpected 'capabilityId' at '{field}'.");
        if (!allowProgram && condition.ProgramId is not null)
            throw Invalid(file, $"Unexpected 'programId' at '{field}'.");
    }

    private static ImmutableArray<UnlockDefinition> MapUnlocks(NarrativeContentDocument document, string file)
    {
        var unlocks = RequireCollection(document.Unlocks, file, "unlocks");
        return unlocks
            .Select(unlock =>
            {
                if (unlock is null)
                    throw Invalid(file, "unlocks cannot contain null entries.");
                return new UnlockDefinition(
                    RequireString(unlock.Id, file, "unlocks[].id"),
                    RequireString(unlock.Name, file, "unlocks[].name"),
                    RequireString(unlock.Description, file, "unlocks[].description"),
                    unlock.InitiallyAvailable);
            })
            .ToImmutableArray();
    }

    private static ImmutableArray<JournalGuideEntryDefinition> MapJournalGuideEntries(
        NarrativeContentDocument document,
        string file)
    {
        var entries = RequireCollection(document.JournalGuideEntries, file, "journalGuideEntries");
        return entries
            .Select(entry => new JournalGuideEntryDefinition(
                RequireString(entry?.Id, file, "journalGuideEntries[].id"),
                RequireString(entry?.Title, file, "journalGuideEntries[].title"),
                RequireString(entry?.Content, file, "journalGuideEntries[].content"),
                RequireCollection(
                    entry?.RequiredUnlockIds,
                    file,
                    "journalGuideEntries[].requiredUnlockIds").ToImmutableArray()))
            .ToImmutableArray();
    }

    private static ImmutableArray<FacilityDefinition> MapFacilities(ActivityContentDocument document, string file)
    {
        var facilities = RequireCollection(document.Facilities, file, "facilities");
        return facilities
            .Select(facility => new FacilityDefinition(
                RequireString(facility?.Id, file, "facilities[].id"),
                RequireString(facility?.Name, file, "facilities[].name"),
                facility!.Kind,
                facility.ExperienceMultiplier,
                facility.CostMultiplier))
            .ToImmutableArray();
    }

    private static ImmutableArray<CourseDefinition> MapCourses(ActivityContentDocument document, string file)
    {
        var courses = RequireCollection(document.Courses, file, "courses");
        return courses
            .Select(course => new CourseDefinition(
                RequireString(course?.Id, file, "courses[].id"),
                RequireString(course?.Name, file, "courses[].name"),
                course!.Kind,
                course.CostPerSecond,
                MapSkillRates(course.ExperiencePerSecond, file, "courses[].experiencePerSecond"),
                RequireCollection(course.AllowedFacilityIds, file, "courses[].allowedFacilityIds").ToImmutableArray()))
            .ToImmutableArray();
    }

    private static ImmutableArray<CompanyDefinition> MapCompanies(ActivityContentDocument document, string file)
    {
        var companies = RequireCollection(document.Companies, file, "companies");
        return companies
            .Select(company =>
            {
                if (company is null)
                    throw Invalid(file, "companies cannot contain null entries.");
                var careers = RequireCollection(company.Careers, file, "companies[].careers")
                    .Select(career =>
                    {
                        if (career is null)
                            throw Invalid(file, "companies[].careers cannot contain null entries.");
                        var ranks = RequireCollection(career.Ranks, file, "companies[].careers[].ranks")
                            .Select(rank =>
                            {
                                if (rank is null)
                                    throw Invalid(file, "companies[].careers[].ranks cannot contain null entries.");
                                return new CompanyRankDefinition(
                                    RequireString(rank.Id, file, "companies[].careers[].ranks[].id"),
                                    RequireString(rank.Name, file, "companies[].careers[].ranks[].name"),
                                    rank.SalaryPerSecond,
                                    rank.ReputationPerSecond,
                                    MapSkillRates(rank.ExperiencePerSecond, file, "companies[].careers[].ranks[].experiencePerSecond"),
                                    MapSkillRates(rank.ReputationWeights, file, "companies[].careers[].ranks[].reputationWeights"),
                                    rank.ReputationSkillFloor,
                                    rank.RequiredCompanyReputation,
                                    MapSkillLevels(rank.RequiredSkills, file, "companies[].careers[].ranks[].requiredSkills"));
                            })
                            .ToImmutableArray();
                        return new CompanyCareerDefinition(
                            RequireString(career.Id, file, "companies[].careers[].id"),
                            RequireString(career.Name, file, "companies[].careers[].name"),
                            ranks);
                    })
                    .ToImmutableArray();
                return new CompanyDefinition(
                    RequireString(company.Id, file, "companies[].id"),
                    RequireString(company.Name, file, "companies[].name"),
                    company.Description ?? string.Empty,
                    careers);
            })
            .ToImmutableArray();
    }

    private static ImmutableArray<CrimeDefinition> MapCrimes(ActivityContentDocument document, string file)
    {
        var crimes = RequireCollection(document.Crimes, file, "crimes");
        return crimes
            .Select(crime =>
            {
                if (crime is null)
                    throw Invalid(file, "crimes cannot contain null entries.");
                if (!double.IsFinite(crime.DurationSeconds) ||
                    crime.DurationSeconds <= 0d ||
                    crime.DurationSeconds > TimeSpan.MaxValue.TotalSeconds)
                {
                    throw Invalid(file, $"Crime '{crime.Id}' durationSeconds must be finite and positive.");
                }
                return new CrimeDefinition(
                    RequireString(crime.Id, file, "crimes[].id"),
                    RequireString(crime.Name, file, "crimes[].name"),
                    crime.Description ?? string.Empty,
                    TimeSpan.FromSeconds(crime.DurationSeconds),
                    crime.Money,
                    crime.Difficulty,
                    MapSkillRates(crime.Experience, file, "crimes[].experience"),
                    MapSkillRates(crime.SuccessWeights, file, "crimes[].successWeights"));
            })
            .ToImmutableArray();
    }

    private static ImmutableDictionary<string, double> MapSkillRates(
        Dictionary<string, double>? rates,
        string file,
        string field)
    {
        if (rates is null)
            throw Invalid(file, $"'{field}' is required.");
        return rates.ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    }

    private static Requirements MapRequirements(RequirementsDocument requirements, string file)
    {
        if (requirements.Skills is null)
            throw Invalid(file, "'requirements.skills' is required.");
        if (requirements.BackdooredServers is null)
            throw Invalid(file, "'requirements.backdooredServers' is required.");
        if (requirements.CompanyReputation is null)
            throw Invalid(file, "'requirements.companyReputation' is required.");
        return new Requirements(
            MapSkillLevels(requirements.Skills, file, "requirements.skills"),
            requirements.Money,
            requirements.InstalledAugmentations,
            requirements.BackdooredServers.ToImmutableArray(),
            requirements.CompanyReputation.ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase));
    }

    private static ImmutableDictionary<string, int> MapSkillLevels(
        Dictionary<string, int>? levels,
        string file,
        string field)
    {
        if (levels is null)
            throw Invalid(file, $"'{field}' is required.");
        return levels.ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    }

    private static ImmutableArray<FactionDefinition> MapFactions(FactionContentDocument document, string file)
    {
        var factions = RequireCollection(document.Factions, file, "factions");
        return factions
            .Select(faction =>
            {
                if (faction is null)
                    throw Invalid(file, "factions cannot contain null entries.");
                if (faction.Requirements is null)
                    throw Invalid(file, "factions[].requirements is required.");
                return new FactionDefinition(
                    RequireString(faction.Id, file, "factions[].id"),
                    RequireString(faction.Name, file, "factions[].name"),
                    RequireString(faction.Description, file, "factions[].description"),
                    MapRequirements(faction.Requirements, file),
                    RequireCollection(faction.Enemies, file, "factions[].enemies").ToImmutableArray(),
                    RequireCollection(faction.WorkKinds, file, "factions[].workKinds").ToImmutableArray());
            })
            .ToImmutableArray();
    }

    private static ImmutableArray<AugmentationDefinition> MapAugmentations(AugmentationContentDocument document, string file)
    {
        var augmentations = RequireCollection(document.Augmentations, file, "augmentations");
        return augmentations
            .Select(augmentation => MapAugmentation(augmentation, file))
            .ToImmutableArray();
    }

    private static AugmentationDefinition MapAugmentation(AugmentationDocument? augmentation, string file)
    {
        if (augmentation is null)
            throw Invalid(file, "augmentations cannot contain null entries.");

        var effects = new Dictionary<AugmentationModifier, double>();
        foreach (var (name, factor) in augmentation.Effects ?? throw Invalid(file, "augmentations[].effects is required."))
        {
            if (!AugmentationModifierNames.TryGetValue(name, out var modifier))
                throw Invalid(file, $"Unknown augmentation effect modifier '{name}'.");
            effects[modifier] = factor;
        }

        return new AugmentationDefinition(
            RequireString(augmentation.Id, file, "augmentations[].id"),
            RequireString(augmentation.Name, file, "augmentations[].name"),
            RequireString(augmentation.Description, file, "augmentations[].description"),
            RequireCollection(augmentation.SellerFactionIds, file, "augmentations[].sellerFactionIds").ToImmutableArray(),
            augmentation.BasePrice,
            augmentation.BaseReputation,
            RequireCollection(augmentation.Prerequisites, file, "augmentations[].prerequisites").ToImmutableArray(),
            effects.ToImmutableDictionary(),
            augmentation.Repeatable);
    }

    private static ImmutableArray<HardwareDefinition> MapHardware(HardwareContentDocument document, string file)
    {
        var hardware = RequireCollection(document.Hardware, file, "hardware");
        return hardware
            .Select(entry => MapHardwareDefinition(entry, file))
            .ToImmutableArray();
    }

    private static HardwareDefinition MapHardwareDefinition(HardwareDocument? hardware, string file)
    {
        if (hardware is null)
            throw Invalid(file, "hardware cannot contain null entries.");

        var effects = RequireCollection(hardware.Effects, file, "hardware[].effects")
            .Select(effect => MapHardwareEffect(effect, file))
            .ToImmutableArray();
        return new HardwareDefinition(
            RequireString(hardware.Id, file, "hardware[].id"),
            RequireString(hardware.Name, file, "hardware[].name"),
            RequireString(hardware.Description, file, "hardware[].description"),
            hardware.Price,
            hardware.OwnershipScope,
            RequireCollection(hardware.Prerequisites, file, "hardware[].prerequisites").ToImmutableArray(),
            effects);
    }

    private static HardwareEffect MapHardwareEffect(HardwareEffectDocument? effect, string file)
    {
        if (effect is null)
            throw Invalid(file, "hardware[].effects cannot contain null entries.");

        return effect.Kind switch
        {
            "unlockPresentation" when effect.UnlockId is null =>
                new UnlockPresentationEffect(
                    RequireString(effect.FeatureId, file, "hardware[].effects[].featureId")),
            "grantGameplayUnlock" when effect.FeatureId is null =>
                new GrantGameplayUnlockEffect(
                    RequireString(effect.UnlockId, file, "hardware[].effects[].unlockId")),
            "unlockPresentation" or "grantGameplayUnlock" =>
                throw Invalid(file, $"Hardware effect '{effect.Kind}' has an unexpected property."),
            _ => throw Invalid(file, $"Unknown hardware effect kind '{effect.Kind}'.")
        };
    }

    private static ImmutableArray<ProgramDefinition> MapPrograms(ProgramContentDocument document, string file)
    {
        var programs = RequireCollection(document.Programs, file, "programs");
        return programs
            .Select(program => MapProgram(program, file))
            .ToImmutableArray();
    }

    private static ProgramDefinition MapProgram(ProgramDocument? program, string file)
    {
        if (program is null)
            throw Invalid(file, "programs cannot contain null entries.");

        var effects = RequireCollection(program.Effects, file, "programs[].effects")
            .Select(effect => MapProgramEffect(effect, file))
            .ToImmutableArray();
        return new ProgramDefinition(
            RequireString(program.Id, file, "programs[].id"),
            RequireString(program.Name, file, "programs[].name"),
            RequireString(program.Description, file, "programs[].description"),
            RequireString(program.Tagline, file, "programs[].tagline"),
            program.Category,
            program.Price,
            effects);
    }

    private static ProgramEffect MapProgramEffect(ProgramEffectDocument? effect, string file)
    {
        if (effect is null)
            throw Invalid(file, "programs[].effects cannot contain null entries.");

        return effect.Kind switch
        {
            "openPort" when effect.Port is null =>
                throw Invalid(file, "Program effect 'openPort' requires 'port'."),
            "openPort" when effect.UnlockId is not null =>
                throw Invalid(file, "Program effect 'openPort' has an unexpected 'unlockId'."),
            "openPort" => new OpenServerPortEffect(effect.Port!.Value),
            "grantUnlock" when effect.UnlockId is null =>
                throw Invalid(file, "Program effect 'grantUnlock' requires 'unlockId'."),
            "grantUnlock" when effect.Port is not null =>
                throw Invalid(file, "Program effect 'grantUnlock' has an unexpected 'port'."),
            "grantUnlock" => new GrantUnlockEffect(effect.UnlockId!),
            _ => throw Invalid(file, $"Unknown program effect kind '{effect.Kind}'.")
        };
    }

    private static BalanceConfig MapBalance(BalanceDocument balance) => new()
    {
        HackChanceSkillFactor = balance.HackChanceSkillFactor,
        HackingChanceMultiplier = balance.HackingChanceMultiplier,
        HackingIntelligenceBonus = balance.HackingIntelligenceBonus,
        HackBalanceFactor = balance.HackBalanceFactor,
        HackingMoneyMultiplier = balance.HackingMoneyMultiplier,
        HackSecurityIncrease = balance.HackSecurityIncrease,
        HackTimeMultiplier = balance.HackTimeMultiplier,
        HackDifficultyFactor = balance.HackDifficultyFactor,
        HackDifficultyBase = balance.HackDifficultyBase,
        HackSkillBase = balance.HackSkillBase,
        HackingSpeedMultiplier = balance.HackingSpeedMultiplier,
        HackingSkillMultiplier = balance.HackingSkillMultiplier,
        StrengthSkillMultiplier = balance.StrengthSkillMultiplier,
        DefenseSkillMultiplier = balance.DefenseSkillMultiplier,
        DexteritySkillMultiplier = balance.DexteritySkillMultiplier,
        AgilitySkillMultiplier = balance.AgilitySkillMultiplier,
        CharismaSkillMultiplier = balance.CharismaSkillMultiplier,
        SkillLogarithmMultiplier = balance.SkillLogarithmMultiplier,
        SkillExperienceOffset = balance.SkillExperienceOffset,
        SkillLevelOffset = balance.SkillLevelOffset,
        BaseHackingExperience = balance.BaseHackingExperience,
        FailedHackExperienceFactor = balance.FailedHackExperienceFactor,
        HackingExperienceDifficultyFactor = balance.HackingExperienceDifficultyFactor,
        HackingExperienceMultiplier = balance.HackingExperienceMultiplier,
        UnfocusedRewardFactor = balance.UnfocusedRewardFactor,
        CrimeExperienceMultiplier = balance.CrimeExperienceMultiplier,
        CrimeFailureExperienceFactor = balance.CrimeFailureExperienceFactor,
        CrimeSkillDivisor = balance.CrimeSkillDivisor,
        CrimeMoneyMultiplier = balance.CrimeMoneyMultiplier,
        ClassCostMultiplier = balance.ClassCostMultiplier,
        ClassExperienceMultiplier = balance.ClassExperienceMultiplier,
        JobSalaryMultiplier = balance.JobSalaryMultiplier,
        JobExperienceMultiplier = balance.JobExperienceMultiplier,
        JobReputationMultiplier = balance.JobReputationMultiplier,
        JobReputationSkillDivisor = balance.JobReputationSkillDivisor,
        FactionWorkReputationPerSecond = balance.FactionWorkReputationPerSecond,
        FactionReputationSkillDivisor = balance.FactionReputationSkillDivisor,
        FactionFieldWorkFactor = balance.FactionFieldWorkFactor,
        FactionSecurityWorkFactor = balance.FactionSecurityWorkFactor,
        FactionWorkExperiencePerSecond = balance.FactionWorkExperiencePerSecond,
        FactionReputationMultiplier = balance.FactionReputationMultiplier,
        FavorReputationBonusPerPoint = balance.FavorReputationBonusPerPoint,
        FavorReputationBase = balance.FavorReputationBase,
        FavorReputationGrowth = balance.FavorReputationGrowth,
        AugmentationPriceMultiplier = balance.AugmentationPriceMultiplier,
        AugmentationReputationMultiplier = balance.AugmentationReputationMultiplier,
        AugmentationQueuePriceGrowth = balance.AugmentationQueuePriceGrowth,
        RepeatableAugmentationCostGrowth = balance.RepeatableAugmentationCostGrowth,
        GrowSecurityIncrease = balance.GrowSecurityIncrease,
        WeakenSecurityDecrease = balance.WeakenSecurityDecrease,
        GrowDurationMultiplier = balance.GrowDurationMultiplier,
        WeakenDurationMultiplier = balance.WeakenDurationMultiplier,
        BackdoorDurationMultiplier = balance.BackdoorDurationMultiplier,
        AnalyzeDurationSeconds = balance.AnalyzeDurationSeconds,
        ServerBaseGrowthIncrement = balance.ServerBaseGrowthIncrement,
        ServerMaximumGrowthRate = balance.ServerMaximumGrowthRate,
        ServerGrowthMultiplier = balance.ServerGrowthMultiplier,
        BotnetProductionMultiplier = balance.BotnetProductionMultiplier,
        BotnetPurchaseCostMultiplier = balance.BotnetPurchaseCostMultiplier,
        BotnetProductionPerLevel = balance.BotnetProductionPerLevel,
        BotnetRamProductionBase = balance.BotnetRamProductionBase,
        BotnetNodeBaseCost = balance.BotnetNodeBaseCost,
        BotnetNodeCostGrowth = balance.BotnetNodeCostGrowth,
        BotnetLevelBaseCost = balance.BotnetLevelBaseCost,
        BotnetLevelCostGrowth = balance.BotnetLevelCostGrowth,
        BotnetRamBaseCost = balance.BotnetRamBaseCost,
        BotnetRamCostGrowth = balance.BotnetRamCostGrowth,
        BotnetCoreBaseCost = balance.BotnetCoreBaseCost,
        BotnetCoreCostGrowth = balance.BotnetCoreCostGrowth,
        BotnetMaxLevel = balance.BotnetMaxLevel,
        BotnetMaxRam = balance.BotnetMaxRam,
        BotnetMaxCores = balance.BotnetMaxCores,
        CloudServerMaxCount = balance.CloudServerMaxCount,
        CloudServerBaseCost = balance.CloudServerBaseCost,
        CloudServerCostGrowth = balance.CloudServerCostGrowth,
        CloudServerRamUpgradeBaseCost = balance.CloudServerRamUpgradeBaseCost,
        CloudServerRamUpgradeCostGrowth = balance.CloudServerRamUpgradeCostGrowth,
        StartingMoney = balance.StartingMoney
    };

    private static ImmutableArray<ServerDefinition> MapServers(ServerDocument[]? servers, string file)
    {
        var entries = RequireCollection(servers, file, "servers");
        return entries
            .Select(server => new ServerDefinition(
                MapServerId(server?.Id, file, "servers[].id"),
                RequireString(server?.Hostname, file, "servers[].hostname"),
                server?.StartingMoney ?? 0m,
                server?.MaximumMoney ?? 0m,
                server?.MinimumSecurity ?? 0d,
                server?.StartingSecurity ?? 0d,
                server?.BaseDifficulty ?? 0d,
                server?.RequiredHackingLevel ?? 0,
                server?.GrowthParameter ?? 0d,
                server?.RamGb ?? 0d,
                RequireCollection(server?.Ports, file, "servers[].ports").ToImmutableArray(),
                server?.RequiredPorts ?? 0,
                server?.StartingRootAccess ?? false))
            .ToImmutableArray();
    }

    private static ImmutableArray<NetworkLink> MapConnections(ConnectionDocument[]? connections, string file)
    {
        var entries = RequireCollection(connections, file, "connections");
        return entries
            .Select(connection => new NetworkLink(
                MapServerId(connection?.From, file, "connections[].from"),
                MapServerId(connection?.To, file, "connections[].to")))
            .ToImmutableArray();
    }

    private static ImmutableArray<InitialFile> MapFiles(FileDocument[]? files, string file)
    {
        var entries = RequireCollection(files, file, "files");
        return entries
            .Select(entry => new InitialFile(
                MapServerId(entry?.ServerId, file, "files[].serverId"),
                RequireString(entry?.Path, file, "files[].path"),
                RequireString(entry?.Content, file, "files[].content")))
            .ToImmutableArray();
    }

    private static T[] RequireCollection<T>(T[]? values, string file, string field)
    {
        if (values is null)
            throw Invalid(file, $"'{field}' is required.");
        if (values.Any(value => value is null))
            throw Invalid(file, $"'{field}' cannot contain null entries.");
        return values;
    }

    private static string RequireString(string? value, string file, string field) =>
        value ?? throw Invalid(file, $"'{field}' is required.");

    private static NullByte.Core.Gameplay.Network.ServerId MapServerId(string? value, string file, string field)
    {
        var text = RequireString(value, file, field);
        if (!NullByte.Core.Gameplay.Network.ServerId.TryCreate(text, out var serverId))
            throw Invalid(file, $"'{field}' must be a non-empty trimmed server ID.");
        return serverId;
    }

    private static ContentLoadException Invalid(string file, string message) =>
        new($"Invalid content file '{file}': {message}", file);
}
