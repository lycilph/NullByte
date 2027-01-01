using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Skills;
using System.Collections.Immutable;

namespace NullByte.Scripting.Tests.Infrastructure;

internal static class TestContent
{
    private static ImmutableDictionary<string, double> Rates(string skillId, double rate) =>
        ImmutableDictionary<string, double>.Empty.Add(skillId, rate);

    private static readonly ImmutableArray<EventRuleDefinition> TutorialRules =
    [
        new EventRuleDefinition(
            "tutorial.expansion.first-script",
            Milestone: true,
            Triggers: [new EventTriggerDefinition("ScriptStarted")],
            Requirements: null,
            Effects:
            [
                new GrantUnlockEffect(UnlockIds.ScriptsInspect),
                new GrantUnlockEffect(UnlockIds.ScriptsControl),
                new GrantUnlockEffect(UnlockIds.BotnetInspect),
                new GrantUnlockEffect(UnlockIds.BotnetPurchase),
                new GrantUnlockEffect(UnlockIds.BotnetUpgrade),
                new GrantUnlockEffect(UnlockIds.ActivitiesLearn),
                new GrantUnlockEffect(UnlockIds.ActivitiesWork),
                new GrantUnlockEffect(UnlockIds.ActivitiesCrime),
                new GrantUnlockEffect(UnlockIds.ActivitiesManage),
                new GrantUnlockEffect(UnlockIds.SystemDialog)
            ],
            Lifetime.Run,
            TutorialOnly: true)
    ];

    private static readonly ImmutableArray<UnlockDefinition> TutorialUnlocks =
    [
        .. TutorialRules[0].Effects
            .OfType<GrantUnlockEffect>()
            .Select(effect => new UnlockDefinition(effect.UnlockId, effect.UnlockId, effect.UnlockId))
    ];

    public static GameContent Starter { get; } = new()
    {
        Rules = TutorialRules,
        Unlocks = TutorialUnlocks,
        Facilities =
        [
            new FacilityDefinition("rothman-university", "Rothman University", FacilityKind.University, 1d, 1m),
            new FacilityDefinition("iron-gym", "Iron Gym", FacilityKind.Gym, 1d, 1m)
        ],
        Courses =
        [
            new CourseDefinition(
                "algorithms",
                "Algorithms",
                FacilityKind.University,
                10m,
                Rates(SkillIds.Hacking, 2d)),
            new CourseDefinition(
                "strength",
                "Strength",
                FacilityKind.Gym,
                10m,
                Rates(SkillIds.Strength, 1d))
        ],
        Companies =
        [
            new CompanyDefinition(
                "pixelworks",
                "Pixelworks",
                "A software studio.",
                [
                    new CompanyCareerDefinition(
                        "software",
                        "Software",
                        [
                            new CompanyRankDefinition(
                                "intern",
                                "Intern",
                                10m,
                                1d,
                                Rates(SkillIds.Hacking, 1d),
                                ImmutableDictionary<string, double>.Empty.Add(SkillIds.Hacking, 1d),
                                0d,
                                0d,
                                ImmutableDictionary<string, int>.Empty)
                        ])
                ])
        ],
        Crimes =
        [
            new CrimeDefinition(
                "shoplift",
                "Shoplift",
                "A petty theft.",
                TimeSpan.FromMilliseconds(100),
                500m,
                0.000001d,
                Rates(SkillIds.Hacking, 1d),
                Rates(SkillIds.Hacking, 1d))
        ],
        Factions =
        [
            new FactionDefinition(
                "test-lab",
                "Test Lab",
                "A research collective.",
                new Requirements(ImmutableDictionary<string, int>.Empty),
                [],
                [FactionWorkKind.Hacking]),
            new FactionDefinition(
                "bright-wardens",
                "Bright Wardens",
                "Corporate wardens.",
                new Requirements(ImmutableDictionary<string, int>.Empty),
                [],
                [FactionWorkKind.Field])
        ],
        Augmentations =
        [
            new AugmentationDefinition(
                "synaptic-bridge",
                "Synaptic Bridge",
                "Think faster.",
                ["test-lab"],
                1_000m,
                0d,
                [],
                ImmutableDictionary<AugmentationModifier, double>.Empty
                    .Add(AugmentationModifier.HackingSkill, 1.1d))
        ]
    };
}
