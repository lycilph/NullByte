using NullByte.Core.Scripting;
using NullByte.Core.Narrative;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace NullByte.Infrastructure.Persistence.Serialization;

/// <summary>Serializes Core save snapshots using the current versioned JSON save format.</summary>
public sealed class GameSaveSerializer
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly SaveFormatMigrationPipeline migrationPipeline = new();

    public string Serialize(GameSaveSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        try
        {
            var envelope = new GameSaveEnvelopeDto
            {
                FormatVersion = SaveFormatMigrationPipeline.CurrentVersion,
                Payload = ToDto(snapshot)
            };
            return JsonSerializer.Serialize(envelope, SerializerOptions);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            throw new SaveFormatException("The game state could not be represented in the current save format.", exception);
        }
    }

    public GameSaveSnapshot Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        try
        {
            var document = JsonNode.Parse(json) as JsonObject
                ?? throw new SaveFormatException("The save document must be a JSON object.");
            var migratedDocument = migrationPipeline.Migrate(document);
            var envelope = migratedDocument.Deserialize<GameSaveEnvelopeDto>(SerializerOptions)
                ?? throw new SaveFormatException("The save document is empty.");
            if (envelope.Payload is null)
                throw new SaveFormatException("The save document is missing its payload.");
            return FromDto(envelope.Payload);
        }
        catch (SaveFormatException) { throw; }
        catch (Exception exception) when (exception is JsonException or FormatException or OverflowException or ArgumentException or InvalidOperationException)
        {
            throw new SaveFormatException("The save document is malformed or contains invalid game state.", exception);
        }
    }

    private static void ValidateDialogueHistory(GameSaveSnapshot snapshot)
    {
        var completedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entryId in snapshot.CompletedDialogueEntryIds)
        {
            if (string.IsNullOrWhiteSpace(entryId) || !completedIds.Add(entryId))
                throw new ArgumentException("The save snapshot contains invalid completed dialogue entry IDs.", nameof(snapshot));
        }

        var choiceEntryIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var choiceSet in snapshot.CommittedDialogueChoices)
        {
            if (choiceSet is null || string.IsNullOrWhiteSpace(choiceSet.EntryId) ||
                !choiceEntryIds.Add(choiceSet.EntryId) || choiceSet.ReplyIds.IsDefault ||
                !completedIds.Contains(choiceSet.EntryId))
                throw new ArgumentException("The save snapshot contains invalid committed dialogue choices.", nameof(snapshot));

            var replyIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var replyId in choiceSet.ReplyIds)
            {
                if (string.IsNullOrWhiteSpace(replyId) || !replyIds.Add(replyId))
                    throw new ArgumentException("The save snapshot contains invalid committed dialogue reply IDs.", nameof(snapshot));
            }
        }

        var pendingIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sceneId in snapshot.PendingDialogueSceneIds)
        {
            if (string.IsNullOrWhiteSpace(sceneId) || !pendingIds.Add(sceneId) || completedIds.Contains(sceneId))
                throw new ArgumentException("The save snapshot contains invalid pending dialogue Scene IDs.", nameof(snapshot));
        }
    }

    private static GameSavePayloadDto ToDto(GameSaveSnapshot snapshot)
    {
        if (snapshot.Servers.IsDefault || snapshot.Connections.IsDefault || snapshot.Files.IsDefault || snapshot.Directories.IsDefault || snapshot.BotnetNodes.IsDefault || snapshot.PurchasedProgramIds.IsDefault || snapshot.FactionInvited.IsDefault || snapshot.FactionJoined.IsDefault || snapshot.QueuedAugmentations.IsDefault || snapshot.ScriptProcesses.IsDefault || snapshot.CompletedMilestoneIds.IsDefault || snapshot.PendingNarrativeDeliveries.IsDefault || snapshot.AcknowledgedNarrativeDeliveryIds.IsDefault || snapshot.CompletedDialogueEntryIds.IsDefault || snapshot.CommittedDialogueChoices.IsDefault || snapshot.PendingDialogueSceneIds.IsDefault || snapshot.Servers.Any(server => server.SupportedPorts.IsDefault || server.OpenedPorts.IsDefault))
            throw new ArgumentException("Save snapshot collections must be initialized.", nameof(snapshot));
        ArgumentNullException.ThrowIfNull(snapshot.PlayerWorkingDirectory);
        if (!double.IsFinite(snapshot.BotnetTotalEarned) || snapshot.BotnetTotalEarned < 0)
            throw new ArgumentException("Botnet lifetime earnings must be finite and non-negative.", nameof(snapshot));
        if (snapshot.BotnetNodes.Any(node => node is null || node.Level < 1 || node.Ram < 1 || !int.IsPow2(node.Ram) || node.Cores < 1))
            throw new ArgumentException("The save snapshot contains invalid botnet node data.", nameof(snapshot));
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot.ContentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot.ContentVersion);
        if (snapshot.ProgressionMode is not ("Tutorial" or "Freeplay"))
            throw new ArgumentException("Progression mode must be Tutorial or Freeplay.", nameof(snapshot));
        if (snapshot.ProgressionRunId is not { } runId || runId == Guid.Empty)
            throw new ArgumentException("A current save snapshot requires a non-empty progression run ID.", nameof(snapshot));
        if (snapshot.CompletedMilestoneIds.Any(string.IsNullOrWhiteSpace) ||
            snapshot.CompletedMilestoneIds.Distinct(StringComparer.Ordinal).Count() != snapshot.CompletedMilestoneIds.Length ||
            (snapshot.ProgressionMode == "Freeplay" && snapshot.CompletedMilestoneIds.Length > 0))
            throw new ArgumentException("The save snapshot contains invalid progression milestone state.", nameof(snapshot));
        ValidateDialogueHistory(snapshot);
        var pendingDeliveryIds = new HashSet<string>(StringComparer.Ordinal);
        var pendingDeliverySequences = new HashSet<long>();
        foreach (var delivery in snapshot.PendingNarrativeDeliveries)
        {
            if (delivery is null || string.IsNullOrWhiteSpace(delivery.Id) ||
                string.IsNullOrWhiteSpace(delivery.ContentId) || string.IsNullOrWhiteSpace(delivery.Act) ||
                string.IsNullOrWhiteSpace(delivery.Category) || string.IsNullOrWhiteSpace(delivery.Message) ||
                !Enum.IsDefined(delivery.Scope) || delivery.Sequence < 1 ||
                !pendingDeliveryIds.Add(delivery.Id) || !pendingDeliverySequences.Add(delivery.Sequence))
                throw new ArgumentException("The save snapshot contains invalid pending narrative deliveries.", nameof(snapshot));
        }
        if (snapshot.AcknowledgedNarrativeDeliveryIds.Any(string.IsNullOrWhiteSpace) ||
            snapshot.AcknowledgedNarrativeDeliveryIds.Distinct(StringComparer.Ordinal).Count() != snapshot.AcknowledgedNarrativeDeliveryIds.Length ||
            snapshot.AcknowledgedNarrativeDeliveryIds.Any(pendingDeliveryIds.Contains))
            throw new ArgumentException("The save snapshot contains invalid narrative acknowledgement state.", nameof(snapshot));
        return new GameSavePayloadDto
        {
            CreatedAt = snapshot.GameCreatedAt,
            PlayerMoney = snapshot.PlayerMoney,
            SimulationTimeTicks = snapshot.SimulationTime.Ticks,
            AccumulatedTimeTicks = snapshot.AccumulatedTime.Ticks,
            SimulationTick = snapshot.SimulationTick,
            SpeedMultiplier = snapshot.SpeedMultiplier,
            ContentId = snapshot.ContentId,
            ContentVersion = snapshot.ContentVersion,
            PlayerSkillExperience = snapshot.PlayerSkillExperience.ToDictionary(),
            RandomState = snapshot.RandomState,
            Servers = snapshot.Servers.Select(server => new GameSaveServerDto
            {
                Id = server.Id.ToString("D"),
                Hostname = server.Hostname,
                Money = server.Money,
                MaximumMoney = server.MaximumMoney,
                MinimumSecurity = server.MinimumSecurity,
                Security = server.Security,
                RamGb = server.RamGb,
                HasRootAccess = server.HasRootAccess,
                BaseDifficulty = server.BaseDifficulty,
                RequiredHackingLevel = server.RequiredHackingLevel,
                GrowthParameter = server.GrowthParameter,
                HasBackdoor = server.HasBackdoor,
                SupportedPorts = server.SupportedPorts.ToList(),
                OpenedPorts = server.OpenedPorts.ToList(),
                RequiredPorts = server.RequiredPorts,
                IsCloudServer = server.IsCloudServer
            }).ToList(),
            Connections = snapshot.Connections.Select(connection => new GameSaveConnectionDto
            {
                FirstServerId = connection.First.ToString("D"),
                SecondServerId = connection.Second.ToString("D")
            }).ToList(),
            Files = snapshot.Files.Select(file => new GameSaveFileDto
            {
                ServerId = file.ServerId.ToString("D"),
                Path = file.Path,
                Content = file.Content,
                Created = file.Created,
                Modified = file.Modified
            }).ToList(),
            Directories = snapshot.Directories.Select(directory => new GameSaveDirectoryDto
            {
                ServerId = directory.ServerId.ToString("D"),
                Path = directory.Path
            }).ToList(),
            PlayerWorkingDirectory = snapshot.PlayerWorkingDirectory,
            HomeServerId = snapshot.HomeServerId?.ToString("D"),
            CurrentServerId = snapshot.CurrentServerId?.ToString("D"),
            DiscoveredServerIds = snapshot.DiscoveredServerIds.Select(id => id.ToString("D")).ToList(),
            Botnet = new GameSaveBotnetDto { TotalEarned = snapshot.BotnetTotalEarned, Nodes = snapshot.BotnetNodes.Select(node => new GameSaveBotnetNodeDto { Level = node.Level, Ram = node.Ram, Cores = node.Cores }).ToList() },
            Activity = snapshot.Activity is { } activity ? new GameSaveActivityDto { Kind = activity.Kind, DefinitionId = activity.DefinitionId, FacilityId = activity.FacilityId, CompanyId = activity.CompanyId, CareerId = activity.CareerId, RankIndex = activity.RankIndex, Repeat = activity.Repeat, Mode = activity.Mode, DurationSeconds = activity.DurationSeconds, ElapsedTicks = activity.ElapsedTicks, CycleSeconds = activity.CycleSeconds, MoneyEarned = activity.MoneyEarned, ExperienceEarned = activity.ExperienceEarned, Attempts = activity.Attempts, Successes = activity.Successes, FactionWorkKind = activity.FactionWorkKind, FactionFavorAtStart = activity.FactionFavorAtStart } : null,
            CompanyReputation = snapshot.CompanyReputation.ToDictionary(),
            Employment = snapshot.Employment.ToDictionary(x => x.Key, x => new GameSaveEmploymentDto { Career = x.Value.Career, Rank = x.Value.Rank }),
            PurchasedProgramIds = snapshot.PurchasedProgramIds.ToList(),
            FactionInvited = snapshot.FactionInvited.ToList(),
            FactionJoined = snapshot.FactionJoined.ToList(),
            FactionReputation = snapshot.FactionReputation.ToDictionary(),
            FactionFavor = snapshot.FactionFavor.ToDictionary(),
            InstalledAugmentations = snapshot.InstalledAugmentations.ToDictionary(),
            QueuedAugmentations = snapshot.QueuedAugmentations.ToList(),
            AugmentationInstallCount = snapshot.AugmentationInstallCount,
            ProgressionMode = snapshot.ProgressionMode,
            ProgressionRunId = snapshot.ProgressionRunId?.ToString("D"),
            CompletedMilestoneIds = snapshot.CompletedMilestoneIds.ToList(),
            HasResolvedHackAttempt = snapshot.HasResolvedHackAttempt,
            CompletedDialogueEntryIds = snapshot.CompletedDialogueEntryIds.ToList(),
            CommittedDialogueChoices = snapshot.CommittedDialogueChoices.Select(choice => new GameSaveDialogueChoiceSetDto
            {
                EntryId = choice.EntryId,
                ReplyIds = choice.ReplyIds.ToList()
            }).ToList(),
            PendingDialogueSceneIds = snapshot.PendingDialogueSceneIds.ToList(),
            PendingNarrativeDeliveries = snapshot.PendingNarrativeDeliveries.Select(delivery => new GameSaveNarrativeDeliveryDto
            {
                Id = delivery.Id,
                ContentId = delivery.ContentId,
                Act = delivery.Act,
                Category = delivery.Category,
                Message = delivery.Message,
                Scope = delivery.Scope.ToString(),
                Sequence = delivery.Sequence
            }).ToList(),
            AcknowledgedNarrativeDeliveryIds = snapshot.AcknowledgedNarrativeDeliveryIds.ToList(),
            ScriptProcesses = snapshot.ScriptProcesses.Select(process => new GameSaveScriptProcessDto
            {
                HostServerId = process.HostServerId.ToString("D"),
                Filename = process.Filename,
                Args = process.Args.IsDefaultOrEmpty ? new List<string>() : process.Args.ToList(),
                Threads = process.Threads,
                StorageId = process.StorageId == Guid.Empty ? null : process.StorageId.ToString("D"),
                StorageEncoding = TaggedStorageEncoding,
                Storage = process.Storage is { Count: > 0 } storageValues
                    ? storageValues.ToDictionary(pair => pair.Key, pair => (JsonNode?)ToValueNode(pair.Value), StringComparer.Ordinal)
                    : new Dictionary<string, JsonNode?>()
            }).ToList()
        };
    }

    private static GameSaveSnapshot FromDto(GameSavePayloadDto payload)
    {
        ArgumentNullException.ThrowIfNull(payload.Servers);
        ArgumentNullException.ThrowIfNull(payload.Connections);
        ArgumentNullException.ThrowIfNull(payload.Files);
        ArgumentNullException.ThrowIfNull(payload.Directories);
        ArgumentNullException.ThrowIfNull(payload.PlayerWorkingDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(payload.ContentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(payload.ContentVersion);
        var servers = payload.Servers.Select(server =>
        {
            ArgumentNullException.ThrowIfNull(server);
            return new GameSaveServerSnapshot(
                ParseServerId(server.Id), server.Hostname, server.Money, server.MaximumMoney,
                server.MinimumSecurity, server.Security, server.RamGb, server.HasRootAccess)
            {
                BaseDifficulty = server.BaseDifficulty,
                RequiredHackingLevel = server.RequiredHackingLevel,
                GrowthParameter = server.GrowthParameter,
                HasBackdoor = server.HasBackdoor,
                SupportedPorts = (server.SupportedPorts ?? []).ToImmutableArray(),
                OpenedPorts = (server.OpenedPorts ?? []).ToImmutableArray(),
                RequiredPorts = server.RequiredPorts,
                IsCloudServer = server.IsCloudServer
            };
        }).ToImmutableArray();
        var connections = payload.Connections.Select(connection =>
        {
            ArgumentNullException.ThrowIfNull(connection);
            return new GameSaveConnectionSnapshot(ParseServerId(connection.FirstServerId), ParseServerId(connection.SecondServerId));
        }).ToImmutableArray();
        return new GameSaveSnapshot(
            payload.CreatedAt, payload.PlayerMoney, TimeSpan.FromTicks(payload.SimulationTimeTicks),
            TimeSpan.FromTicks(payload.AccumulatedTimeTicks), payload.SimulationTick, payload.SpeedMultiplier,
            servers, connections, payload.ContentId, payload.ContentVersion, payload.RandomState)
        {
            PlayerSkillExperience = (payload.PlayerSkillExperience ?? []).ToImmutableDictionary(StringComparer.Ordinal),
            Files = payload.Files.Select(file =>
            {
                ArgumentNullException.ThrowIfNull(file);
                return new GameSaveFileSnapshot(ParseServerId(file.ServerId), file.Path, file.Content, file.Created, file.Modified);
            }).ToImmutableArray(),
            Directories = payload.Directories.Select(directory =>
            {
                ArgumentNullException.ThrowIfNull(directory);
                return new GameSaveDirectorySnapshot(ParseServerId(directory.ServerId), directory.Path);
            }).ToImmutableArray(),
            PlayerWorkingDirectory = payload.PlayerWorkingDirectory,
            HomeServerId = ParseOptionalServerId(payload.HomeServerId),
            CurrentServerId = ParseOptionalServerId(payload.CurrentServerId),
            DiscoveredServerIds = (payload.DiscoveredServerIds ?? []).Select(ParseServerId).ToImmutableArray(),
            BotnetTotalEarned = payload.Botnet?.TotalEarned ?? 0,
            BotnetNodes = (payload.Botnet?.Nodes ?? []).Select(node => new GameSaveBotnetNodeSnapshot(node.Level, node.Ram, node.Cores)).ToImmutableArray(),
            Activity = payload.Activity is { } activity ? new GameSaveActivitySnapshot(activity.Kind, activity.DefinitionId, activity.FacilityId, activity.CompanyId, activity.CareerId, activity.RankIndex, activity.Repeat, activity.Mode, activity.DurationSeconds, activity.ElapsedTicks, activity.CycleSeconds, activity.MoneyEarned, activity.ExperienceEarned, activity.Attempts, activity.Successes, activity.FactionWorkKind, activity.FactionFavorAtStart) : null,
            CompanyReputation = (payload.CompanyReputation ?? []).ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            Employment = (payload.Employment ?? []).ToImmutableDictionary(x => x.Key, x => new GameSaveEmploymentSnapshot(x.Value.Career, x.Value.Rank), StringComparer.OrdinalIgnoreCase),
            PurchasedProgramIds = (payload.PurchasedProgramIds ?? []).ToImmutableArray(),
            FactionInvited = (payload.FactionInvited ?? []).ToImmutableArray(),
            FactionJoined = (payload.FactionJoined ?? []).ToImmutableArray(),
            FactionReputation = (payload.FactionReputation ?? []).ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            FactionFavor = (payload.FactionFavor ?? []).ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            InstalledAugmentations = (payload.InstalledAugmentations ?? []).ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            QueuedAugmentations = (payload.QueuedAugmentations ?? []).ToImmutableArray(),
            AugmentationInstallCount = payload.AugmentationInstallCount,
            ProgressionMode = payload.ProgressionMode,
            ProgressionRunId = ParseProgressionRunId(payload.ProgressionRunId),
            CompletedMilestoneIds = payload.CompletedMilestoneIds.ToImmutableArray(),
            HasResolvedHackAttempt = payload.HasResolvedHackAttempt ?? true,
            CompletedDialogueEntryIds = (payload.CompletedDialogueEntryIds ?? []).ToImmutableArray(),
            CommittedDialogueChoices = (payload.CommittedDialogueChoices ?? []).Select(choice =>
            {
                ArgumentNullException.ThrowIfNull(choice);
                return new GameSaveDialogueChoiceSetSnapshot(choice.EntryId, (choice.ReplyIds ?? []).ToImmutableArray());
            }).ToImmutableArray(),
            PendingDialogueSceneIds = (payload.PendingDialogueSceneIds ?? []).ToImmutableArray(),
            PendingNarrativeDeliveries = (payload.PendingNarrativeDeliveries ?? []).Select(delivery =>
            {
                ArgumentNullException.ThrowIfNull(delivery);
                if (!Enum.TryParse<NarrativeDeliveryScope>(delivery.Scope, ignoreCase: false, out var scope) ||
                    !Enum.IsDefined(scope))
                    throw new FormatException($"Narrative delivery '{delivery.Id}' has an unknown scope '{delivery.Scope}'.");
                return new NarrativeDelivery(
                    delivery.Id, delivery.ContentId, delivery.Act, delivery.Category,
                    delivery.Message, scope, delivery.Sequence);
            }).ToImmutableArray(),
            AcknowledgedNarrativeDeliveryIds = (payload.AcknowledgedNarrativeDeliveryIds ?? []).ToImmutableArray(),
            ScriptProcesses = (payload.ScriptProcesses ?? []).Select(process =>
            {
                ArgumentNullException.ThrowIfNull(process);
                if (process.StorageEncoding is not null &&
                    !string.Equals(process.StorageEncoding, TaggedStorageEncoding, StringComparison.Ordinal))
                    throw new FormatException($"Unknown script storage encoding '{process.StorageEncoding}'.");

                var storage = process.Storage ?? new Dictionary<string, JsonNode?>();
                var restoredStorage = process.StorageEncoding == TaggedStorageEncoding
                    ? storage.ToImmutableDictionary(
                        pair => pair.Key, pair => FromValueNode(pair.Value), StringComparer.Ordinal)
                    : storage.ToImmutableDictionary(
                        pair => pair.Key, pair => FromLegacyValueNode(pair.Value), StringComparer.Ordinal);

                return new GameSaveScriptProcessSnapshot(
                    ParseServerId(process.HostServerId), process.Filename, (process.Args ?? []).ToImmutableArray(), process.Threads)
                {
                    StorageId = ParseStorageId(process.StorageId),
                    Storage = restoredStorage
                };
            }).ToImmutableArray()
        };
    }

    // Script storage values serialize as tagged JSON objects, not raw JSON values: the tag preserves
    // the exact numeric type a script stored (int32 vs int64 vs real), which raw JSON numbers cannot
    // distinguish and unboxing casts such as (int)value depend on after a reload. On load, bare JSON
    // values (written by the interim raw-number representation before tagging) are still accepted:
    // numbers become int/long/real by fit, strings/booleans/null/arrays/objects map naturally.
    // Encoding is declared per process so legacy raw maps can contain any key, including
    // names that happen to resemble the tagged-value envelope.
    private const string TaggedStorageEncoding = "tagged-v1";
    private const string StorageKindNull = "null";
    private const string StorageKindBool = "bool";
    private const string StorageKindInt32 = "int32";
    private const string StorageKindInt64 = "int64";
    private const string StorageKindReal = "real";
    private const string StorageKindText = "text";
    private const string StorageKindList = "list";
    private const string StorageKindMap = "map";

    private static JsonObject ToValueNode(PersistedScriptValue? value)
    {
        var result = new JsonObject();
        switch (value)
        {
            case null:
            case PersistedScriptValue.NullValue:
                result["kind"] = StorageKindNull;
                break;
            case PersistedScriptValue.BoolValue boolean:
                result["kind"] = StorageKindBool;
                result["boolValue"] = boolean.Value;
                break;
            case PersistedScriptValue.Int32Value integer:
                result["kind"] = StorageKindInt32;
                result["int32Value"] = integer.Value;
                break;
            case PersistedScriptValue.Int64Value longInteger:
                result["kind"] = StorageKindInt64;
                result["int64Value"] = longInteger.Value;
                break;
            case PersistedScriptValue.RealValue real:
                if (!double.IsFinite(real.Value))
                    throw new ArgumentException("A stored real number must be finite.");
                result["kind"] = StorageKindReal;
                result["realValue"] = real.Value;
                break;
            case PersistedScriptValue.TextValue text:
                result["kind"] = StorageKindText;
                result["textValue"] = text.Value ?? string.Empty;
                break;
            case PersistedScriptValue.ListValue list:
                result["kind"] = StorageKindList;
                result["items"] = new JsonArray(
                    list.Items.IsDefaultOrEmpty ? [] : list.Items.Select(ToValueNode).ToArray<JsonNode?>());
                break;
            case PersistedScriptValue.MapValue map:
                result["kind"] = StorageKindMap;
                var entries = new JsonObject();
                if (map.Entries is { Count: > 0 })
                {
                    foreach (var (key, entryValue) in map.Entries)
                        entries[key] = ToValueNode(entryValue);
                }

                result["entries"] = entries;
                break;
            default:
                throw new ArgumentException($"Unknown script storage value type '{value.GetType().Name}'.");
        }

        result["$storageValue"] = true;
        return result;
    }

    private static PersistedScriptValue FromLegacyValueNode(JsonNode? node) => node switch
    {
        null => PersistedScriptValue.Null,
        JsonObject obj when IsLegacyTaggedStorageObject(obj) =>
            FromTaggedValue(obj, obj["kind"]?.GetValue<string>()),
        JsonObject obj => new PersistedScriptValue.MapValue(
            obj.ToImmutableDictionary(
                pair => pair.Key, pair => FromLegacyValueNode(pair.Value), StringComparer.Ordinal)),
        JsonArray array => new PersistedScriptValue.ListValue(
            array.Select(FromLegacyValueNode).ToImmutableArray()),
        JsonValue value => FromRawValue(value),
        _ => throw new FormatException("A script storage value has an unsupported JSON shape.")
    };

    // The short-lived tagged writer did not emit StorageEncoding. Recognize its complete
    // envelope shape for compatibility, but treat marker-like user objects as ordinary maps.
    private static bool IsLegacyTaggedStorageObject(JsonObject obj)
    {
        if (obj["$storageValue"] is not JsonValue marker ||
            !marker.TryGetValue<bool>(out var isTagged) ||
            !isTagged ||
            obj["kind"] is not JsonValue kindNode ||
            !kindNode.TryGetValue<string>(out var kind))
            return false;

        return kind switch
        {
            StorageKindNull => true,
            StorageKindBool => obj["boolValue"] is not null,
            StorageKindInt32 => obj["int32Value"] is not null,
            StorageKindInt64 => obj["int64Value"] is not null,
            StorageKindReal => obj["realValue"] is not null,
            StorageKindText => obj["textValue"] is not null,
            StorageKindList => obj["items"] is JsonArray,
            StorageKindMap => obj["entries"] is JsonObject,
            _ => false
        };
    }

    private static PersistedScriptValue FromValueNode(JsonNode? node) => node switch
    {
        null => PersistedScriptValue.Null,
        JsonObject obj when IsTaggedStorageObject(obj) =>
            FromTaggedValue(obj, obj["kind"]?.GetValue<string>()),
        JsonObject obj => new PersistedScriptValue.MapValue(
            obj.ToImmutableDictionary(pair => pair.Key, pair => FromValueNode(pair.Value), StringComparer.Ordinal)),
        JsonArray array => new PersistedScriptValue.ListValue(
            array.Select(FromValueNode).ToImmutableArray()),
        JsonValue value => FromRawValue(value),
        _ => throw new FormatException("A script storage value has an unsupported JSON shape.")
    };

    private static bool IsTaggedStorageObject(JsonObject obj)
    {
        if (!obj.TryGetPropertyValue("$storageValue", out var marker))
            return false;

        if (marker is JsonValue jsonValue && jsonValue.TryGetValue<bool>(out var isTagged) && isTagged)
            return true;

        throw new FormatException("A script storage value has an invalid tag marker.");
    }

    private static PersistedScriptValue FromTaggedValue(JsonObject obj, string? kind) => kind switch
    {
        StorageKindNull => PersistedScriptValue.Null,
        StorageKindBool => new PersistedScriptValue.BoolValue(RequiredValue<bool>(obj, "boolValue")),
        StorageKindInt32 => new PersistedScriptValue.Int32Value(RequiredValue<int>(obj, "int32Value")),
        StorageKindInt64 => new PersistedScriptValue.Int64Value(RequiredValue<long>(obj, "int64Value")),
        StorageKindReal => FiniteReal(RequiredValue<double>(obj, "realValue")),
        StorageKindText => new PersistedScriptValue.TextValue(RequiredValue<string>(obj, "textValue")),
        StorageKindList => new PersistedScriptValue.ListValue(
            RequiredArray(obj, "items").Select(FromValueNode).ToImmutableArray()),
        StorageKindMap => new PersistedScriptValue.MapValue(
            RequiredObject(obj, "entries").ToImmutableDictionary(
                pair => pair.Key, pair => FromValueNode(pair.Value), StringComparer.Ordinal)),
        _ => throw new FormatException($"A script storage value has the unknown kind '{kind}'.")
    };

    private static T RequiredValue<T>(JsonObject obj, string propertyName)
    {
        var node = obj[propertyName]
            ?? throw new FormatException($"A tagged script storage value is missing '{propertyName}'.");
        return node.GetValue<T>();
    }

    private static JsonArray RequiredArray(JsonObject obj, string propertyName) =>
        obj[propertyName] as JsonArray
        ?? throw new FormatException($"A tagged script storage value is missing array '{propertyName}'.");

    private static JsonObject RequiredObject(JsonObject obj, string propertyName) =>
        obj[propertyName] as JsonObject
        ?? throw new FormatException($"A tagged script storage value is missing object '{propertyName}'.");

    private static PersistedScriptValue FiniteReal(double value) => double.IsFinite(value)
        ? new PersistedScriptValue.RealValue(value)
        : throw new FormatException("A script storage real number must be finite.");

    private static PersistedScriptValue FromRawValue(JsonValue value) => value.GetValueKind() switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => PersistedScriptValue.Null,
        JsonValueKind.True or JsonValueKind.False =>
            new PersistedScriptValue.BoolValue(value.GetValue<bool>()),
        JsonValueKind.String => new PersistedScriptValue.TextValue(value.GetValue<string>() ?? string.Empty),
        JsonValueKind.Number => FromRawNumber(value.GetValue<JsonElement>()),
        _ => throw new FormatException("A script storage value has an unsupported JSON shape.")
    };

    private static PersistedScriptValue FromRawNumber(JsonElement element)
    {
        if (element.TryGetInt32(out var int32))
            return new PersistedScriptValue.Int32Value(int32);
        if (element.TryGetInt64(out var int64))
            return new PersistedScriptValue.Int64Value(int64);
        if (element.TryGetDouble(out var real) && double.IsFinite(real))
            return new PersistedScriptValue.RealValue(real);
        throw new FormatException("A script storage number is out of range.");
    }

    private static Guid ParseStorageId(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return Guid.Empty;
        if (!Guid.TryParse(value, out var id))
            throw new FormatException($"Script storage ID '{value}' is not a valid identifier.");
        return id;
    }

    private static Guid? ParseProgressionRunId(string? value)
    {
        if (value is null)
            return null;
        if (!Guid.TryParse(value, out var id) || id == Guid.Empty)
            throw new FormatException($"Progression run ID '{value}' is not a valid identifier.");
        return id;
    }

    private static Guid? ParseOptionalServerId(string? value) => value is null ? null : ParseServerId(value);

    private static Guid ParseServerId(string value)
    {
        if (!Guid.TryParse(value, out var id) || id == Guid.Empty)
            throw new FormatException($"Server ID '{value}' is not a valid stable server identifier.");
        return id;
    }
}
