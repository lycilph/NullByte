namespace NullByte.Domain.Facts;

/// <summary>
/// Describes a hack attempt that reached its completed outcome, whether successful or not.
/// </summary>
public sealed record HackCompletedFact(
    string TargetHostname,
    bool Succeeded,
    decimal MoneyTransferred,
    double SecurityAfter) : IGameFact
{
    public string Id => GameFactIds.HackCompleted;
    public string Hostname => TargetHostname;
}
