using System.Text.Json.Serialization;

namespace NullByte.Content;

public sealed class ContentProjectDefinition
{
    public int FormatVersion { get; set; }
    public NarrativeContentDefinition Narrative { get; set; } = new();
    public NetworkContentReference Network { get; set; } = new();
    public ProgressionContentReference Progression { get; set; } = new();

    [JsonIgnore]
    public NarrativeDiscoveriesDefinition NarrativeDefinition { get; set; } = new();

    [JsonIgnore]
    public NetworkContentDefinition? NetworkDefinition { get; set; }

    [JsonIgnore]
    public ProgressionContentDefinition? ProgressionDefinition { get; set; }
}

public sealed class NarrativeContentDefinition
{
    public string Discoveries { get; set; } = string.Empty;
}

public sealed class NetworkContentReference
{
    public string Definition { get; set; } = string.Empty;
}

public sealed class ProgressionContentReference
{
    public string Definition { get; set; } = string.Empty;
}

public sealed class NarrativeDiscoveryDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Hostname { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string Requirement { get; set; } = string.Empty;
    public string? Message { get; set; }
    public string FileContent { get; set; } = string.Empty;
}

public sealed class NarrativeDiscoveriesDefinition
{
    public List<NarrativeDiscoveryDefinition> Discoveries { get; set; } = [];
}
