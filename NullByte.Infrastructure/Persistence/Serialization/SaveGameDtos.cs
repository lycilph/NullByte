namespace NullByte.Infrastructure.Persistence.Serialization;

internal sealed class SaveGameEnvelopeDto
{
    public required int FormatVersion { get; init; }
    public required SaveGamePayloadDto Payload { get; init; }
}

internal sealed class SaveGamePayloadDto
{
    public required DateTimeOffset CreatedAt { get; init; }
    public required decimal PlayerMoney { get; init; }
    public required long SimulationTimeTicks { get; init; }
    public required long AccumulatedTimeTicks { get; init; }
    public required long SimulationTick { get; init; }
    public required double SpeedMultiplier { get; init; }
    public required string ContentId { get; init; }
    public required string ContentVersion { get; init; }
    public required List<SaveGameServerDto> Servers { get; init; }
    public required List<SaveGameConnectionDto> Connections { get; init; }
    public Dictionary<string, double>? PlayerSkillExperience { get; init; }
}

internal sealed class SaveGameServerDto
{
    public required string Id { get; init; }
    public required string Hostname { get; init; }
    public required decimal Money { get; init; }
    public required decimal MaximumMoney { get; init; }
    public required double MinimumSecurity { get; init; }
    public required double Security { get; init; }
    public required double RamGb { get; init; }
    public required bool HasRootAccess { get; init; }
    public double BaseDifficulty { get; init; }
    public int RequiredHackingLevel { get; init; } = 1;
    public double GrowthParameter { get; init; }
    public bool HasBackdoor { get; init; }
}

internal sealed class SaveGameConnectionDto
{
    public required string FirstServerId { get; init; }
    public required string SecondServerId { get; init; }
}
