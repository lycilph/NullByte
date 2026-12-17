namespace NullByte.Core.Integrations;

/// <summary>Lifecycle state of the optional external integration host.</summary>
public enum IntegrationHostState
{
    Stopped,
    Starting,
    Running,
    Stopping,
    Faulted
}
