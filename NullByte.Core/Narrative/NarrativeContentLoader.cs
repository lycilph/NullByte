using NullByte.Content;
namespace NullByte.Core.Narrative;

public sealed class NarrativeContentLoader
{
    public NarrativeContentCatalog Load(string projectDirectory)
    {
        var project = ContentProjectSerializer.Load(projectDirectory);
        var entries = project.NarrativeEventsDefinition.Events.Select(CreateEntry).ToArray();
        var discoveries = project.NarrativeDefinition.Discoveries.Select(CreateDiscovery);
        var progression = project.ProgressionDefinition is null ? null : new ProgressionRuntimeCatalog(project.ProgressionDefinition, entries);
        return new NarrativeContentCatalog(entries, discoveries, progression);
    }
    private static NarrativeEntry CreateEntry(NarrativeEventDefinition definition)
    {
        if (!Enum.TryParse<NarrativeAct>(definition.Act, true, out var act))
            throw new InvalidDataException($"Unknown narrative act '{definition.Act}' for event '{definition.Id}'.");
        return new NarrativeEntry(definition.Id, act, definition.MilestoneId, definition.Text);
    }
    private static NarrativeDiscovery CreateDiscovery(NarrativeDiscoveryDefinition definition)
    {
        if (!Enum.TryParse<NarrativeDiscoveryRequirement>(definition.Requirement, true, out var requirement))
            throw new InvalidDataException($"Unknown narrative discovery requirement '{definition.Requirement}' for '{definition.Id}'.");
        if (string.IsNullOrWhiteSpace(definition.FileContent))
            throw new InvalidDataException($"Narrative discovery '{definition.Id}' must define virtual file content.");
        return new NarrativeDiscovery(definition.Id, definition.Hostname, definition.Path, requirement, definition.Message, definition.FileContent);
    }
}
