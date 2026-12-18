using System.Text.Json;

namespace NullByte.Infrastructure.ContentEditing;

/// <summary>Resolves and persists the source Content directory used by the editor.</summary>
public sealed class ContentEditorRootResolver
{
    private readonly string settingsPath;

    public ContentEditorRootResolver(string? settingsPath = null)
    {
        this.settingsPath = settingsPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NullByte", "ContentEditor", "settings.json");
    }

    /// <summary>
    /// Resolves in command-line, saved-setting, executable ancestry, then current-directory ancestry order.
    /// Returns null when no source content directory can be found.
    /// </summary>
    public string? Resolve(IEnumerable<string> arguments, string executableDirectory, string currentDirectory)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentException.ThrowIfNullOrWhiteSpace(executableDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(currentDirectory);

        var args = arguments.ToArray();
        for (var index = 0; index < args.Length; index++)
        {
            if (!args[index].Equals("--content", StringComparison.OrdinalIgnoreCase))
                continue;
            if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
                throw new ArgumentException("The --content argument requires a directory path.", nameof(arguments));
            return ValidateExplicitRoot(args[index + 1]);
        }

        var savedRoot = ReadSavedRoot();
        if (savedRoot is not null && TryValidateRoot(savedRoot, out var validatedSavedRoot))
            return validatedSavedRoot;

        return FindDefaultContentRoot(executableDirectory) ?? FindDefaultContentRoot(currentDirectory);
    }

    public string ValidateExplicitRoot(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var root = NormalizeRoot(path);
        if (!File.Exists(Path.Combine(root, "manifest.json")))
            throw new DirectoryNotFoundException($"No manifest.json was found in '{root}'. Select the source Content directory.");
        if (IsBuildOutputPath(root))
            throw new InvalidOperationException($"'{root}' is inside a bin output directory. Select the source Content directory instead.");
        return root;
    }

    /// <summary>Resolves and validates a package root from an explicitly selected manifest file.</summary>
    public string ValidateManifestPath(string manifestPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
        var fullPath = Path.GetFullPath(manifestPath);
        if (!string.Equals(Path.GetFileName(fullPath), "manifest.json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select the package's manifest.json file.", nameof(manifestPath));
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("The selected manifest.json file does not exist.", fullPath);

        var root = Path.GetDirectoryName(fullPath)
            ?? throw new ArgumentException("The selected manifest does not have a containing directory.", nameof(manifestPath));
        if (IsBuildOutputPath(root))
            throw new InvalidOperationException($"'{root}' is inside a bin output directory. Select source content instead.");

        return Path.GetFullPath(root);
    }

    public void Save(string contentRoot)
    {
        var root = ValidateExplicitRoot(contentRoot);
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, JsonSerializer.Serialize(new Settings(root), new JsonSerializerOptions { WriteIndented = true }));
    }

    public static bool IsBuildOutputPath(string path) =>
        Path.GetFullPath(path).Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => segment.Equals("bin", StringComparison.OrdinalIgnoreCase));

    private string? ReadSavedRoot()
    {
        try
        {
            if (!File.Exists(settingsPath))
                return null;
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(settingsPath))?.ContentRoot;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private string? FindDefaultContentRoot(string startDirectory)
    {
        DirectoryInfo? current = new(Path.GetFullPath(startDirectory));
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Content");
            if (TryValidateDefaultRoot(candidate, out var root))
                return root;
            current = current.Parent;
        }

        return null;
    }

    private static bool TryValidateDefaultRoot(string candidate, out string root)
    {
        root = string.Empty;
        var manifestPath = Path.Combine(candidate, "manifest.json");
        if (!File.Exists(manifestPath) || IsBuildOutputPath(candidate))
            return false;

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            if (!document.RootElement.TryGetProperty("contentId", out var id) ||
                id.ValueKind != JsonValueKind.String ||
                !string.Equals(id.GetString(), "nullbyte.default", StringComparison.Ordinal))
                return false;

            root = Path.GetFullPath(candidate);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    private static bool TryValidateRoot(string candidate, out string root)
    {
        root = string.Empty;
        try
        {
            root = NormalizeRoot(candidate);
            return File.Exists(Path.Combine(root, "manifest.json")) && !IsBuildOutputPath(root);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string NormalizeRoot(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (File.Exists(Path.Combine(fullPath, "manifest.json")))
            return fullPath;
        var nestedContent = Path.Combine(fullPath, "Content");
        return File.Exists(Path.Combine(nestedContent, "manifest.json")) ? nestedContent : fullPath;
    }

    private sealed record Settings(string ContentRoot);
}
