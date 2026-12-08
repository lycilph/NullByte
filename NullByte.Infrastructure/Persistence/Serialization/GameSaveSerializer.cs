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
        if (snapshot.Servers.IsDefault || snapshot.Connections.IsDefault)
            throw new ArgumentException("Save snapshot collections must be initialized.", nameof(snapshot));
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot.ContentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot.ContentVersion);
        return new SaveGamePayloadDto
        {
            CreatedAt = snapshot.CreatedAt,
            PlayerMoney = snapshot.PlayerMoney,
            SimulationTimeTicks = snapshot.SimulationTime.Ticks,
            AccumulatedTimeTicks = snapshot.AccumulatedTime.Ticks,
            SimulationTick = snapshot.SimulationTick,
            SpeedMultiplier = snapshot.SpeedMultiplier,
            ContentId = snapshot.ContentId,
            ContentVersion = snapshot.ContentVersion,
            PlayerSkillExperience = snapshot.PlayerSkillExperience.ToDictionary(),
            Servers = snapshot.Servers.Select(server => new SaveGameServerDto
            {
                Id = server.Id.ToString("N"),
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
                HasBackdoor = server.HasBackdoor
            }).ToList(),
            Connections = snapshot.Connections.Select(connection => new SaveGameConnectionDto
            {
                FirstServerId = connection.First.ToString("N"),
                SecondServerId = connection.Second.ToString("N")
            }).ToList()
        };
    }

    private static GameSaveSnapshot FromDto(SaveGamePayloadDto payload)
    {
        ArgumentNullException.ThrowIfNull(payload.Servers);
        ArgumentNullException.ThrowIfNull(payload.Connections);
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
                HasBackdoor = server.HasBackdoor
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
            servers, connections, payload.ContentId, payload.ContentVersion)
        {
            PlayerSkillExperience = (payload.PlayerSkillExperience ?? []).ToImmutableDictionary(StringComparer.Ordinal)
        };
    }

    private static Guid ParseServerId(string value)
    {
        if (!Guid.TryParseExact(value, "N", out var id) || id == Guid.Empty)
            throw new FormatException($"Server ID '{value}' is not a valid stable server identifier.");
        return id;
    }
}
