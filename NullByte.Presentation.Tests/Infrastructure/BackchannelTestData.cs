using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Scripting;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Infrastructure;

internal static class BackchannelTestData
{
    public static FactionsQueryResult Factions(params FactionStandingQueryResult[] factions) => new([.. factions]);

    public static FactionStandingQueryResult Faction(
        string id,
        string? name = null,
        string description = "Channel description.",
        bool invited = false,
        bool joined = false,
        bool blocked = false,
        double reputation = 0d,
        double favor = 0d,
        FactionWorkKind[]? workKinds = null,
        string[]? enemies = null,
        FactionRequirementQueryResult[]? requirements = null) =>
        new(
            id,
            name ?? id,
            description,
            invited,
            joined,
            reputation,
            favor,
            blocked,
            "No additional requirements",
            workKinds is null ? [FactionWorkKind.Hacking] : [.. workKinds],
            enemies is null ? [] : [.. enemies],
            requirements is null ? [] : [.. requirements]);

    public static FactionRequirementQueryResult Requirement(
        RequirementKind kind,
        string label,
        string current,
        string required,
        bool met) =>
        new(kind, label, current, required, met);

    public static AugmentationCatalogQueryResult Catalog(
        AugmentationOfferQueryResult[]? offers = null,
        string[]? queued = null,
        (string Id, int Level)[]? installed = null,
        int installCount = 0,
        (string Id, double Value)[]? favorBefore = null,
        (string Id, double Value)[]? favorAfter = null,
        (string Id, int Level)[]? installedAfter = null) =>
        new(
            offers is null ? [] : [.. offers],
            queued is null ? [] : [.. queued],
            installed is null ? [] : installed.Select(item => new InstalledAugmentationQueryResult(item.Id, item.Level)).ToImmutableArray(),
            installCount)
        {
            FavorBeforeInstallation = ToDoubleMap(favorBefore),
            FavorAfterInstallation = ToDoubleMap(favorAfter),
            InstalledAfterInstallation = installedAfter is null
                ? ImmutableDictionary<string, int>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase)
                : installedAfter.ToImmutableDictionary(item => item.Id, item => item.Level, StringComparer.OrdinalIgnoreCase)
        };

    public static AugmentationOfferQueryResult Offer(
        string id,
        string? name = null,
        string sellerFactionId = "",
        string[]? sellerFactionIds = null,
        decimal price = 100m,
        double reputationRequired = 0d,
        bool repeatable = false,
        AugmentationAvailability availability = AugmentationAvailability.Available,
        string[]? prerequisites = null,
        (AugmentationModifier Modifier, double Multiplier)[]? effects = null,
        int installedLevel = 0,
        int queuedCount = 0) =>
        new(
            id,
            name ?? id,
            $"{name ?? id} description.",
            sellerFactionId,
            price,
            reputationRequired,
            repeatable,
            availability,
            prerequisites is null ? [] : [.. prerequisites],
            (effects ?? [(AugmentationModifier.HackingSkill, 1.1d)])
                .Select(effect => new AugmentationEffectQueryResult(effect.Modifier, effect.Multiplier))
                .ToImmutableArray(),
            installedLevel,
            queuedCount,
            sellerFactionIds is null ? [] : [.. sellerFactionIds]);

    public static PlayerView Player(decimal money = 0m) =>
        new(money, "home", "home", string.Empty, 1, 0d);

    public static GameView View(decimal money = 0m, string[]? unlocks = null, ActivityView? activity = null) =>
        FakeGame.CreateView(
            player: Player(money),
            unlocked: unlocks is null ? [] : [.. unlocks],
            activity: activity);

    private static ImmutableDictionary<string, double> ToDoubleMap((string Id, double Value)[]? entries) =>
        entries is null
            ? ImmutableDictionary<string, double>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase)
            : entries.ToImmutableDictionary(entry => entry.Id, entry => entry.Value, StringComparer.OrdinalIgnoreCase);
}

internal sealed class FakeScriptSuspender : IScriptSuspender
{
    private readonly List<string> events;

    public FakeScriptSuspender(List<string>? events = null) => this.events = events ?? [];

    public int Calls { get; private set; }

    public Task SuspendAsync(CancellationToken cancellationToken = default)
    {
        Calls++;
        events.Add("suspend");
        return Task.CompletedTask;
    }
}
