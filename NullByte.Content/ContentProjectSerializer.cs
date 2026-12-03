using System.Text.Json;
using System.Text.Json.Serialization;

namespace NullByte.Content;

public static class ContentProjectSerializer
{
    public const int CurrentFormatVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static ContentProjectDefinition Load(string projectDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);

        var root = Path.GetFullPath(projectDirectory);
        var projectPath = Path.Combine(root, "content.json");

        if (!File.Exists(projectPath))
            throw new FileNotFoundException("The content project file could not be found.", projectPath);

        ContentProjectDefinition? project;
        try
        {
            project = JsonSerializer.Deserialize<ContentProjectDefinition>(File.ReadAllText(projectPath), JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Content project JSON is invalid: {ex.Message}", ex);
        }

        if (project is null)
            throw new InvalidDataException("Content project JSON did not contain a project definition.");
        if (project.FormatVersion != CurrentFormatVersion)
            throw new InvalidDataException($"Unsupported content format version {project.FormatVersion}. Expected {CurrentFormatVersion}.");
        if (string.IsNullOrWhiteSpace(project.Narrative.Discoveries))
            throw new InvalidDataException("The narrative discoveries path cannot be empty.");

        if (string.IsNullOrWhiteSpace(project.Narrative.Events))
            throw new InvalidDataException("The narrative events path cannot be empty. Add an events file to the content project; events are not supplied by the runtime.");
        var discoveryPath = ResolveRelativePath(root, project.Narrative.Discoveries);
        var eventsPath = ResolveRelativePath(root, project.Narrative.Events);
        if (!File.Exists(discoveryPath))
            throw new FileNotFoundException("The narrative discoveries file could not be found.", discoveryPath);

        if (!File.Exists(eventsPath))
            throw new FileNotFoundException("The narrative events file could not be found. Add the referenced events.json file to the content project; no default events are available.", eventsPath);
        try
        {
            var events = JsonSerializer.Deserialize<NarrativeEventsDefinition>(File.ReadAllText(eventsPath), JsonOptions);
            if (events is null) throw new InvalidDataException("Narrative events JSON did not contain a definition.");
            project.Narrative.Events = NormalizeRelativePath(root, eventsPath);
            project.NarrativeEventsDefinition = events;
            var discoveries = JsonSerializer.Deserialize<NarrativeDiscoveriesDefinition>(File.ReadAllText(discoveryPath), JsonOptions);
            if (discoveries is null)
                throw new InvalidDataException("Narrative discoveries JSON did not contain a definition.");

            project.Narrative.Discoveries = NormalizeRelativePath(root, discoveryPath);
            project.NarrativeDefinition = discoveries;

            if (!string.IsNullOrWhiteSpace(project.Network.Definition))
            {
                var networkPath = ResolveRelativePath(root, project.Network.Definition);
                if (!File.Exists(networkPath))
                    throw new FileNotFoundException("The network definition file could not be found.", networkPath);

                var network = JsonSerializer.Deserialize<NetworkContentDefinition>(File.ReadAllText(networkPath), JsonOptions);
                if (network is null)
                    throw new InvalidDataException("Network JSON did not contain a definition.");

                project.Network.Definition = NormalizeRelativePath(root, networkPath);
                project.NetworkDefinition = network;
            }

            if (!string.IsNullOrWhiteSpace(project.Progression.Definition))
            {
                var progressionPath = ResolveRelativePath(root, project.Progression.Definition);
                if (!File.Exists(progressionPath))
                    throw new FileNotFoundException("The progression definition file could not be found.", progressionPath);

                var progression = JsonSerializer.Deserialize<ProgressionContentDefinition>(File.ReadAllText(progressionPath), JsonOptions);
                if (progression is null)
                    throw new InvalidDataException("Progression JSON did not contain a definition.");

                ProgressionContentValidator.Validate(progression);
                project.Progression.Definition = NormalizeRelativePath(root, progressionPath);
                project.ProgressionDefinition = progression;
            }

            return project;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Content project data JSON is invalid: {ex.Message}", ex);
        }
    }

    public static void Save(string projectDirectory, ContentProjectDefinition project)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        ArgumentNullException.ThrowIfNull(project);

        if (project.FormatVersion != CurrentFormatVersion)
            throw new InvalidDataException($"Unsupported content format version {project.FormatVersion}. Expected {CurrentFormatVersion}.");

        if (project.ProgressionDefinition is not null)
            ProgressionContentValidator.Validate(project.ProgressionDefinition);

        if (string.IsNullOrWhiteSpace(project.Narrative.Discoveries))
            throw new InvalidDataException("The narrative discoveries path cannot be empty.");
        if (string.IsNullOrWhiteSpace(project.Narrative.Events))
            throw new InvalidDataException("The narrative events path cannot be empty.");

        var root = Path.GetFullPath(projectDirectory);
        Directory.CreateDirectory(root);
        var discoveryPath = ResolveRelativePath(root, project.Narrative.Discoveries);
        var eventsPath = ResolveRelativePath(root, project.Narrative.Events);
        Directory.CreateDirectory(Path.GetDirectoryName(discoveryPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(eventsPath)!);

        File.WriteAllText(Path.Combine(root, "content.json"), JsonSerializer.Serialize(project, JsonOptions));
        File.WriteAllText(discoveryPath, JsonSerializer.Serialize(project.NarrativeDefinition, JsonOptions));
        File.WriteAllText(eventsPath, JsonSerializer.Serialize(project.NarrativeEventsDefinition, JsonOptions));

        if (!string.IsNullOrWhiteSpace(project.Network.Definition) && project.NetworkDefinition is not null)
        {
            var networkPath = ResolveRelativePath(root, project.Network.Definition);
            Directory.CreateDirectory(Path.GetDirectoryName(networkPath)!);
            File.WriteAllText(networkPath, JsonSerializer.Serialize(project.NetworkDefinition, JsonOptions));
        }

        if (!string.IsNullOrWhiteSpace(project.Progression.Definition) && project.ProgressionDefinition is not null)
        {
            var progressionPath = ResolveRelativePath(root, project.Progression.Definition);
            Directory.CreateDirectory(Path.GetDirectoryName(progressionPath)!);
            File.WriteAllText(progressionPath, JsonSerializer.Serialize(project.ProgressionDefinition, JsonOptions));
        }
    }

    private static string ResolveRelativePath(string root, string relativePath)
    {
        if (Path.IsPathRooted(relativePath))
            throw new InvalidDataException($"Content paths must be relative: '{relativePath}'.");

        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        var relativeToRoot = Path.GetRelativePath(root, fullPath);

        if (relativeToRoot == ".." ||
            relativeToRoot.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            throw new InvalidDataException($"Content path escapes the project directory: '{relativePath}'.");

        return fullPath;
    }

    private static string NormalizeRelativePath(string root, string path)
        => Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
}
