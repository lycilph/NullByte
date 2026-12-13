using NullByte.Content.Progression;
using NullByte.Core.Gameplay;
using System.Collections.Immutable;
using System.Text.Json;

namespace NullByte.Infrastructure.Content;

/// <summary>Loads and validates authored progression content, projecting programs for the M7 runtime.</summary>
public sealed class ProgramCatalogProvider : IProgramCatalogProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ContentManifestProvider manifestProvider;
    private readonly IGameFactVocabulary factVocabulary;

    public ProgramCatalogProvider()
        : this(new ContentManifestProvider())
    {
    }

    public ProgramCatalogProvider(ContentManifestProvider manifestProvider)
        : this(manifestProvider, new GameFactVocabulary())
    {
    }

    public ProgramCatalogProvider(ContentManifestProvider manifestProvider, IGameFactVocabulary factVocabulary)
    {
        ArgumentNullException.ThrowIfNull(manifestProvider);
        ArgumentNullException.ThrowIfNull(factVocabulary);
        this.manifestProvider = manifestProvider;
        this.factVocabulary = factVocabulary;
    }

    public ProgramCatalog Load()
    {
        var path = manifestProvider.GetContentFilePath("progression");
        var json = File.ReadAllText(path);
        var definition = JsonSerializer.Deserialize<ProgressionContentDefinition>(json, JsonOptions)
            ?? throw new InvalidDataException("The progression content is empty.");

        var errors = new ProgressionContentValidator().Validate(definition).ToList();
        if (definition.Milestones is not null)
        {
            for (var index = 0; index < definition.Milestones.Count; index++)
            {
                var milestone = definition.Milestones[index];
                if (milestone is not null && !factVocabulary.IsKnown(milestone.FactId))
                {
                    errors.Add(new ProgressionContentValidationError(
                        "progression.fact.unknown",
                        $"milestones[{index}].factId",
                        $"Gameplay fact '{milestone.FactId}' is not registered in the code-owned fact vocabulary."));
                }
            }
        }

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
                program.GrantedCapabilityIds!.Select(id => id!).ToImmutableArray()))
            .ToImmutableArray();

        return new ProgramCatalog(offers);
    }
}
