namespace NullByte.Core.Integrations;

/// <summary>Immutable status information for the external integration host.</summary>
public sealed record IntegrationHostStatus(
    IntegrationHostState State,
    Uri? Endpoint = null,
    string? FailureMessage = null)
{
    public static IntegrationHostStatus Stopped { get; } = new(IntegrationHostState.Stopped);
}
