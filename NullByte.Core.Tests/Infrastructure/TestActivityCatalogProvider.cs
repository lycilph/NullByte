using NullByte.Core.Gameplay.Catalogs;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Infrastructure;

/// <summary>Small explicit authored-catalogue substitute for Core tests.</summary>
public sealed class TestActivityCatalogProvider : IActivityCatalogProvider
{
    public static TestActivityCatalogProvider Instance { get; } = new();

    public ActivityCatalogDefinition Load()
    {
        var hacking = ImmutableDictionary<string, double>.Empty.Add("hacking", 1);
        var charisma = ImmutableDictionary<string, double>.Empty.Add("charisma", 1);
        var levels = ImmutableDictionary<string, int>.Empty;
        var rank = new ActivityRankDefinition(
            "Entry level",
            1,
            0.1,
            0,
            levels,
            hacking,
            hacking,
            0);

        return new ActivityCatalogDefinition(
            [
                new("computer-science", "Study", 0, hacking, ["rothman-university"]),
                new("algorithms", "Study", 40, hacking)
            ],
            [
                new("rothman-university", "Study", 1, 1),
                new("summit-university", "Study", 2, 3)
            ],
            [
                new("pixelworks",
                [
                    new("software", [rank]),
                    new("security", [rank with { ExperiencePerSecond = charisma, ReputationWeights = charisma }])
                ])
            ],
            [
                new("shoplift", 5, 100, 1, hacking, hacking),
                new("deal-drugs", 10, 2400, 1, charisma, charisma)
            ]);
    }
}
