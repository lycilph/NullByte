namespace NullByte.Domain.Facts;

/// <summary>Describes a successfully completed backdoor installation.</summary>
public sealed record BackdoorInstalledFact(Guid ServerId, string Hostname) : IGameFact
{
    public string Id => GameFactIds.BackdoorInstalled;
}
