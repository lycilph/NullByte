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
            var envelope = new SaveGameEnvelopeDto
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
            var envelope = migratedDocument.Deserialize<SaveGameEnvelopeDto>(SerializerOptions)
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

    private static SaveGamePayloadDto ToDto(GameSaveSnapshot snapshot)
    {
        if (snapshot.Servers.IsDefault || snapshot.Connections.IsDefault || snapshot.Files.IsDefault || snapshot.Directories.IsDefault || snapshot.BotnetNodes.IsDefault || snapshot.PurchasedProgramIds.IsDefault || snapshot.FactionInvited.IsDefault || snapshot.FactionJoined.IsDefault || snapshot.QueuedAugmentations.IsDefault || snapshot.ScriptProcesses.IsDefault || snapshot.Servers.Any(server => server.SupportedPorts.IsDefault || server.OpenedPorts.IsDefault))
            throw new ArgumentException("Save snapshot collections must be initialized.", nameof(snapshot));
        ArgumentNullException.ThrowIfNull(snapshot.PlayerWorkingDirectory);
        if (!double.IsFinite(snapshot.BotnetTotalEarned) || snapshot.BotnetTotalEarned < 0)
            throw new ArgumentException("Botnet lifetime earnings must be finite and non-negative.", nameof(snapshot));
        if (snapshot.BotnetNodes.Any(node => node is null || node.Level < 1 || node.Ram < 1 || !int.IsPow2(node.Ram) || node.Cores < 1))
            throw new ArgumentException("The save snapshot contains invalid botnet node data.", nameof(snapshot));
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot.ContentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot.ContentVersion);
        return new SaveGamePayloadDto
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
            Servers = snapshot.Servers.Select(server => new SaveGameServerDto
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
            Connections = snapshot.Connections.Select(connection => new SaveGameConnectionDto
            {
                FirstServerId = connection.First.ToString("D"),
                SecondServerId = connection.Second.ToString("D")
            }).ToList(),
            Files = snapshot.Files.Select(file => new SaveGameFileDto
            {
                ServerId = file.ServerId.ToString("D"),
                Path = file.Path,
                Content = file.Content,
                Created = file.Created,
                Modified = file.Modified
            }).ToList(),
            Directories = snapshot.Directories.Select(directory => new SaveGameDirectoryDto
            {
                ServerId = directory.ServerId.ToString("D"),
                Path = directory.Path
            }).ToList(),
            PlayerWorkingDirectory = snapshot.PlayerWorkingDirectory,
            HomeServerId = snapshot.HomeServerId?.ToString("D"),
            CurrentServerId = snapshot.CurrentServerId?.ToString("D"),
            DiscoveredServerIds = snapshot.DiscoveredServerIds.Select(id => id.ToString("D")).ToList(),
            Botnet = new SaveGameBotnetDto { TotalEarned = snapshot.BotnetTotalEarned, Nodes = snapshot.BotnetNodes.Select(node => new SaveGameBotnetNodeDto { Level = node.Level, Ram = node.Ram, Cores = node.Cores }).ToList() },
            Activity = snapshot.Activity is { } activity ? new SaveGameActivityDto { Kind = activity.Kind, DefinitionId = activity.DefinitionId, FacilityId = activity.FacilityId, CompanyId = activity.CompanyId, CareerId = activity.CareerId, RankIndex = activity.RankIndex, Repeat = activity.Repeat, Mode = activity.Mode, DurationSeconds = activity.DurationSeconds, ElapsedTicks = activity.ElapsedTicks, CycleSeconds = activity.CycleSeconds, MoneyEarned = activity.MoneyEarned, ExperienceEarned = activity.ExperienceEarned, Attempts = activity.Attempts, Successes = activity.Successes, FactionWorkKind = activity.FactionWorkKind, FactionFavorAtStart = activity.FactionFavorAtStart } : null,
            CompanyReputation = snapshot.CompanyReputation.ToDictionary(),
            Employment = snapshot.Employment.ToDictionary(x => x.Key, x => new SaveGameEmploymentDto { Career = x.Value.Career, Rank = x.Value.Rank }),
            PurchasedProgramIds = snapshot.PurchasedProgramIds.ToList(),
            FactionInvited = snapshot.FactionInvited.ToList(),
            FactionJoined = snapshot.FactionJoined.ToList(),
            FactionReputation = snapshot.FactionReputation.ToDictionary(),
            FactionFavor = snapshot.FactionFavor.ToDictionary(),
            InstalledAugmentations = snapshot.InstalledAugmentations.ToDictionary(),
            QueuedAugmentations = snapshot.QueuedAugmentations.ToList(),
            AugmentationInstallCount = snapshot.AugmentationInstallCount,
            ScriptProcesses = snapshot.ScriptProcesses.Select(process => new SaveGameScriptProcessDto
            {
                HostServerId = process.HostServerId.ToString("D"),
                Filename = process.Filename,
                Args = process.Args.IsDefaultOrEmpty ? new List<string>() : process.Args.ToList(),
                Threads = process.Threads
            }).ToList()
        };
    }

    private static GameSaveSnapshot FromDto(SaveGamePayloadDto payload)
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
            ScriptProcesses = (payload.ScriptProcesses ?? []).Select(process =>
            {
                ArgumentNullException.ThrowIfNull(process);
                return new GameSaveScriptProcessSnapshot(
                    ParseServerId(process.HostServerId), process.Filename, (process.Args ?? []).ToImmutableArray(), process.Threads);
            }).ToImmutableArray()
        };
    }

    private static Guid? ParseOptionalServerId(string? value) => value is null ? null : ParseServerId(value);

    private static Guid ParseServerId(string value)
    {
        if (!Guid.TryParse(value, out var id) || id == Guid.Empty)
            throw new FormatException($"Server ID '{value}' is not a valid stable server identifier.");
        return id;
    }
}
