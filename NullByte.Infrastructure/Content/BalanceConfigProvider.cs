using NullByte.Content.Balance;
using NullByte.Core.Gameplay.Catalogs;
using System.Collections.Immutable;
using System.Text.Json;

namespace NullByte.Infrastructure.Content;

/// <summary>Loads and validates authored balance values without depending on Domain models.</summary>
public sealed class BalanceConfigProvider : IBalanceConfigProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    private readonly ContentManifestProvider manifestProvider;

    public BalanceConfigProvider()
        : this(new ContentManifestProvider())
    {
    }

    public BalanceConfigProvider(string manifestPath)
        : this(new ContentManifestProvider(manifestPath))
    {
    }

    public BalanceConfigProvider(ContentManifestProvider manifestProvider)
    {
        ArgumentNullException.ThrowIfNull(manifestProvider);
        this.manifestProvider = manifestProvider;
    }

    public BalanceConfigDefinition Load()
    {
        var contentPath = manifestProvider.GetContentFilePath("balance");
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
}
