using NullByte.Content;

namespace NullByte.Core.Narrative;

public sealed class NarrativeContentLoader
{
    public NarrativeContentCatalog Load(string projectDirectory)
    {
        var project = ContentProjectSerializer.Load(projectDirectory);
        var discoveries = project.NarrativeDefinition.Discoveries.Select(CreateDiscovery);
        return new NarrativeContentCatalog(NarrativeContentCatalog.Default.Entries, discoveries);
    }

    private static NarrativeDiscovery CreateDiscovery(NarrativeDiscoveryDefinition definition)
    {
        if (!Enum.TryParse<NarrativeDiscoveryRequirement>(definition.Requirement, true, out var requirement))
            throw new InvalidDataException($"Unknown narrative discovery requirement '{definition.Requirement}' for '{definition.Id}'.");

        return new NarrativeDiscovery(
            definition.Id,
            definition.Hostname,
            definition.Path,
            requirement,
            definition.Message);
    }
}
