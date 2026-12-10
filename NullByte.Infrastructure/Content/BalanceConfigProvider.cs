using System.Collections.Immutable;
using System.Text.Json;
using NullByte.Content.Balance;
using NullByte.Core.Gameplay;

namespace NullByte.Infrastructure.Content;

/// <summary>Loads and validates authored balance values without depending on Domain models.</summary>
public sealed class BalanceConfigProvider : IBalanceConfigProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly string manifestPath;

    public BalanceConfigProvider()
        : this(Path.Combine(AppContext.BaseDirectory, "Content", "manifest.json"))
    {
    }

    public BalanceConfigProvider(string manifestPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
        this.manifestPath = Path.GetFullPath(manifestPath);
    }

    public BalanceConfigDefinition Load()
    {
        var contentPath = ResolveContentPath();
        var definition = JsonSerializer.Deserialize<BalanceConfigContentDefinition>(
            File.ReadAllText(contentPath),
            JsonOptions) ?? throw new InvalidDataException("The balance content is empty.");

        var errors = new BalanceConfigContentValidator().Validate(definition);
        if (errors.Count > 0)
        {
            var details = string.Join(
                Environment.NewLine,
                errors.Select(error => $"{error.Path}: {error.Message}"));
            throw new InvalidDataException($"The balance content is invalid:{Environment.NewLine}{details}");
        }

        return new BalanceConfigDefinition(
            definition.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase));
    }

    private string ResolveContentPath()
    {
        using var stream = File.OpenRead(manifestPath);
        using var document = JsonDocument.Parse(stream);

        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("balance", out var property) ||
            property.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(property.GetString()))
        {
            throw new InvalidDataException(
                $"The content manifest '{manifestPath}' must declare a non-empty 'balance' file.");
        }

        var relativePath = property.GetString()!;
        if (Path.IsPathRooted(relativePath))
            throw new InvalidDataException("The 'balance' manifest entry must be a relative path.");

        var directory = Path.GetDirectoryName(manifestPath)!;
        var path = Path.GetFullPath(Path.Combine(directory, relativePath));
        var prefix = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The 'balance' manifest entry must resolve within the content directory.");

        return path;
    }
}
