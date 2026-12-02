using NullByte.Core.Domain;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Scripting.Progression;
using NullByte.Core.Services;

namespace NullByte.Core.Scripting;

/// <summary>
/// Provides the augmentations sub-API for scripts. It only reads, through <see cref="AugmentationService"/>.
/// </summary>
public sealed class NullByteAugmentationsApi : INullByteAugmentationsApi
{
    private readonly AugmentationService augmentations;
    private readonly NarrativeState? narrative;

    public NullByteAugmentationsApi(AugmentationService augmentations, NarrativeState? narrative = null)
    {
        this.augmentations = augmentations ?? throw new ArgumentNullException(nameof(augmentations));
        this.narrative = narrative;
    }

    public IReadOnlyList<string> GetAugmentations()
    {
        Require();
        return augmentations.Catalog.Augmentations.Select(augmentation => augmentation.Name).ToArray();
    }

    public IReadOnlyList<string> GetInstalled()
    {
        Require();
        return augmentations.State.Installed.Keys.Order(StringComparer.Ordinal).ToArray();
    }

    public IReadOnlyList<string> GetQueued()
    {
        Require();
        return augmentations.State.Queued.ToArray();
    }

    public IReadOnlyList<string> GetOffered(string faction)
    {
        Require();
        ArgumentException.ThrowIfNullOrWhiteSpace(faction);

        return augmentations.Catalog.GetOfferedBy(faction).Select(augmentation => augmentation.Name).ToArray();
    }

    public AugmentationInfo? GetInfo(string augmentation)
    {
        Require();
        ArgumentException.ThrowIfNullOrWhiteSpace(augmentation);

        return augmentations.Catalog.TryGet(augmentation, out var definition) ? ToInfo(definition) : null;
    }

    public double GetPrice(string augmentation)
    {
        Require();
        return augmentations.GetPrice(Find(augmentation));
    }

    public double GetReputationRequirement(string augmentation)
    {
        Require();
        return augmentations.GetReputationRequirement(Find(augmentation));
    }

    public int GetInstallCount()
    {
        Require();
        return augmentations.State.InstallCount;
    }

    private AugmentationDefinition Find(string augmentation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(augmentation);

        return augmentations.Catalog.TryGet(augmentation, out var definition)
            ? definition
            : throw new ArgumentException($"Unknown augmentation '{augmentation}'.", nameof(augmentation));
    }

    private AugmentationInfo ToInfo(AugmentationDefinition augmentation) => new(
        augmentation.Name,
        augmentation.Description,
        augmentation.Factions.ToArray(),
        augmentations.GetPrice(augmentation),
        augmentations.GetReputationRequirement(augmentation),
        augmentation.Prerequisites.ToArray(),
        augmentation.Effects.ToDictionary(effect => ToScriptName(effect.Key), effect => effect.Value),
        augmentations.State.GetInstalledLevel(augmentation.Name),
        augmentations.State.GetQueuedCount(augmentation.Name),
        augmentation.Repeatable);

    private static string ToScriptName(ModifierKind kind)
    {
        var name = kind.ToString();

        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    private void Require() => narrative?.EnsureCapability("augmentations.inspect");
}
