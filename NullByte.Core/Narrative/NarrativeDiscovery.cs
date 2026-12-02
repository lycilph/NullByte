namespace NullByte.Core.Narrative;

public enum NarrativeDiscoveryRequirement
{
    Optional,
    Required
}

public sealed record NarrativeDiscovery(
    string Id,
    string Hostname,
    string Path,
    NarrativeDiscoveryRequirement Requirement,
    string? Message = null,
    string FileContent = "");
