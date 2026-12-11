using System.Collections.Immutable;
using System.Text.Json;
using NullByte.Content.Progression;
using NullByte.Core.Gameplay;

namespace NullByte.Infrastructure.Content;

/// <summary>Loads and validates authored progression content, projecting programs for the M7 runtime.</summary>
public sealed class ProgramCatalogProvider : IProgramCatalogProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ContentManifestProvider manifestProvider;

    public ProgramCatalogProvider()
        : this(new ContentManifestProvider())
    {
    }

    public ProgramCatalogProvider(ContentManifestProvider manifestProvider)
    {
        ArgumentNullException.ThrowIfNull(manifestProvider);
        this.manifestProvider = manifestProvider;
    }

    public ProgramCatalog Load()
    {
        var path = manifestProvider.GetContentFilePath("progression");
        var json = File.ReadAllText(path);
        var definition = JsonSerializer.Deserialize<ProgressionContentDefinition>(json, JsonOptions)
            ?? throw new InvalidDataException("The progression content is empty.");

        var errors = new ProgressionContentValidator().Validate(definition);
        if (errors.Count > 0)
        {
            var details = string.Join(
                Environment.NewLine,
                errors.Select(error => $"{error.Path}: {error.Message}"));
            throw new InvalidDataException($"The progression content is invalid:{Environment.NewLine}{details}");
        }

        var offers = definition.Programs!
            .Select(program => new ProgramOffer(
                program!.Id,
                program.Name,
                program.Description,
                program.Price,
                program.GrantedCapabilityIds!.Select(id => id!).ToImmutableArray(),
                ProgramCatalog.GetOpensPort(program.Id)))
            .ToImmutableArray();

        return new ProgramCatalog(offers);
    }
}
