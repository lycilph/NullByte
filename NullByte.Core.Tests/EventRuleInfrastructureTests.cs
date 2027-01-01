using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;
using ProgramPurchasedEvent = NullByte.Core.Gameplay.Programs.ProgramPurchased;

namespace NullByte.Core.Tests;

public sealed class EventRuleInfrastructureTests
{
    [Fact]
    public void EventCatalogue_CoversEveryConcreteGameEventType()
    {
        var eventIds = typeof(GameEvent).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(GameEvent).IsAssignableFrom(type))
            .Select(type => type.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            eventIds,
            EventCatalogue.Events.Select(entry => entry.Id).Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void EventCatalogue_IllustrativeEventsExposeDocumentedFilterProperties()
    {
        AssertProperties("HackCompleted", "succeeded", "targetHostname", "moneyStolen", "securityAfter", "experienceGained");
        AssertProperties("ServerConnected", "hostname", "previousHostname");
        AssertProperties("FileCreated", "hostname", "path", "isDirectory");
        AssertProperties("ActivityStarted", "target", "mode");
        AssertProperties("CrimeCompleted", "succeeded", "crimeId", "moneyAwarded", "experienceGained");
        AssertProperties("ScriptStarted", "filename", "hostname", "threads", "ramCost");
        AssertProperties("FileRead", "hostname", "path");
        AssertProperties("ServersDiscovered", "servers.length");

        var serverCount = EventCatalogue.FindEvent("ServersDiscovered")!.Properties.Single();
        Assert.Equal(RuleFieldType.Integer, serverCount.Type);
        Assert.Contains(RuleFilterOperator.GreaterThan, serverCount.Operators);
    }

    [Fact]
    public void EventCatalogue_AdvertisedPropertiesReadTypedValuesFromPayloads()
    {
        GameEvent[] samples =
        [
            new StatusInspected(),
            new ServersDiscovered(["n00dles"]),
            new ServerConnected("n00dles", "home"),
            new ServerPortOpened("n00dles", ServerPort.Ssh, 1, 2),
            new RootAccessGranted("n00dles"),
            new AnalyzeCompleted(
                1,
                new AnalyzeResult(
                    "n00dles",
                    true,
                    false,
                    1,
                    [new AnalyzePortStatus(ServerPort.Ssh, true)],
                    100m,
                    200m,
                    3d,
                    1d,
                    5,
                    2d,
                    1d,
                    4d)),
            new HackCompleted(1, "n00dles", true, 10m, 3d, 1d),
            new GrowCompleted(1, "n00dles", 20m, 3d, 1d),
            new WeakenCompleted(1, "n00dles", 0.5d, 2d, 1d),
            new BackdoorCompleted(1, "n00dles"),
            new SleepCompleted(1),
            new SkillLevelGained(SkillIds.Hacking, 1, 2),
            new OperationCanceled(1, "hack", "n00dles", Actor.Terminal),
            new WorkingDirectoryChanged("home", "notes"),
            new FileCreated("home", "a.txt", false),
            new FileModified("home", "a.txt"),
            new FileDeleted("home", "a.txt", false),
            new FileRead("home", "a.txt"),
            new MoneyEarned(100m, 100m, "test", Actor.System),
            new ActivityStarted(new ActivityTarget.Study("algorithms", "rothman-university"), ActivityMode.Focused),
            new ActivityStopped(new ActivityTarget.Training("strength", "iron-gym"), ActivityStopReason.Completed),
            new CrimeCompleted("mug", true, 100m, TestContent.HackingRates(1d)),
            new CompanyHired("omnitech", "software", "intern"),
            new CompanyPromoted("omnitech", "software", "intern", "analyst"),
            new HardwarePurchased("kestrel-ix", 100m, HardwareOwnershipScope.Permanent),
            new ScriptStarted(1, "home", "a.cs", 1, 0d),
            new ScriptKillRequested([1]),
            new AugmentationPurchased("augmentation", "faction", 100m),
            new AugmentationInstalled("augmentation", 1),
            new PrestigeCompleted(1),
            new BotnetNodePurchased(0, 100m),
            new BotnetNodeUpgraded(0, BotnetUpgradeKind.Level, 50m),
            new CloudServerPurchased(default, "cloud-one", 8, 100m),
            new CloudServerUpgraded(default, "cloud-one", 8, 16, 100m),
            new CloudServerRenamed(default, "cloud-one", "cloud-old"),
            new FactionInvited("faction"),
            new FactionJoined("faction"),
            new ProgramPurchasedEvent("brutessh", 100m),
            new NarrativeEntryAdded(1, "entry", "text", Lifetime.Run),
            new UnlockGranted("unlock", Lifetime.Run),
            new DiscoveryRecorded("discovery"),
            new DialogueSceneQueued("scene", "notice"),
            new DialogueEntryCompleted("scene"),
            new RuleApplied("rule", Lifetime.Run)
        ];

        Assert.Equal(EventCatalogue.Events.Length, samples.Length);
        foreach (var sample in samples)
        {
            Assert.True(EventCatalogue.TryGetEventId(sample, out var eventId));
            var definition = EventCatalogue.FindEvent(eventId)!;
            Assert.Equal(sample.GetType().Name, definition.Id);
            foreach (var property in definition.Properties)
            {
                Assert.True(
                    EventCatalogue.TryReadProperty(sample, eventId, property.Name, out var value),
                    $"{eventId}.{property.Name} should be readable.");
                switch (property.Type)
                {
                    case RuleFieldType.Boolean:
                        Assert.IsType<RuleBooleanFilterValue>(value);
                        break;
                    case RuleFieldType.String:
                        Assert.IsType<RuleStringFilterValue>(value);
                        break;
                    case RuleFieldType.Integer:
                    case RuleFieldType.Number:
                        Assert.IsType<RuleNumberFilterValue>(value);
                        break;
                    default:
                        Assert.Fail($"{eventId}.{property.Name} uses unsupported event property type {property.Type}.");
                        break;
                }
            }
        }
    }

    [Fact]
    public void EventCatalogue_AllEntriesExposeMetadataAndValidOperators()
    {
        var allOperators = Enum.GetValues<RuleFilterOperator>();
        foreach (var eventEntry in EventCatalogue.Events)
        {
            Assert.False(string.IsNullOrWhiteSpace(eventEntry.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(eventEntry.Description));
            foreach (var property in eventEntry.Properties)
            {
                Assert.False(string.IsNullOrWhiteSpace(property.DisplayName));
                Assert.False(string.IsNullOrWhiteSpace(property.Description));
                Assert.NotEmpty(property.Operators);
                Assert.All(property.Operators, op => Assert.Contains(op, allOperators));
                if (property.Type != RuleFieldType.String)
                    Assert.False(property.AllowsStringComparison);
            }
        }
    }

    [Fact]
    public void EffectCatalogue_CoversEveryRuleEffectImplementation()
    {
        RuleEffect[] samples =
        [
            new GrantUnlockEffect("unlock"),
            new LogEntryEffect("entry"),
            new RecordDiscoveryEffect("discovery"),
            new QueueDialogueSceneEffect("dialogue"),
            new EvaluateFactionInvitationsEffect()
        ];
        var implementationTypes = typeof(RuleEffect).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(RuleEffect).IsAssignableFrom(type))
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToArray();
        var sampleTypes = samples.Select(effect => effect.GetType())
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(implementationTypes, sampleTypes);
        Assert.Equal(samples.Length, EffectCatalogue.Effects.Length);
        foreach (var sample in samples)
        {
            Assert.True(EffectCatalogue.TryGetDefinition(sample, out var definition));
            Assert.Equal(EffectCatalogue.GetIdentifier(sample), definition.Id);
            Assert.False(string.IsNullOrWhiteSpace(definition.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.All(definition.Properties, property =>
            {
                Assert.True(property.Required);
                Assert.False(string.IsNullOrWhiteSpace(property.Name));
            });
        }

        var grant = EffectCatalogue.Find("grantUnlock")!;
        var field = Assert.Single(grant.Properties);
        Assert.Equal("unlockId", field.Name);
        Assert.Equal(RuleFieldType.ContentReference, field.Type);
        Assert.Equal(ContentReferenceKind.Unlock, field.ReferenceKind);
    }

    [Fact]
    public void ConditionCatalogue_CoversEveryConditionImplementationAndContexts()
    {
        NarrativeCondition[] samples =
        [
            new AllOfCondition([new ProgramOwnedCondition("program")]),
            new AnyOfCondition([new ProgramOwnedCondition("program")]),
            new NotCondition(new ProgramOwnedCondition("program")),
            new MilestoneCompletedCondition("milestone"),
            new DialogueEntryCompletedCondition("entry"),
            new DialogueChoiceRecordedCondition("entry", "reply"),
            new DiscoveryReadCondition("discovery"),
            new CapabilityAvailableCondition("unlock"),
            new ProgramOwnedCondition("program"),
            new FactionInvitationEligibleCondition()
        ];
        var implementationTypes = typeof(NarrativeCondition).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(NarrativeCondition).IsAssignableFrom(type))
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToArray();
        var sampleTypes = samples.Select(condition => condition.GetType())
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(implementationTypes, sampleTypes);
        Assert.Equal(samples.Length, ConditionCatalogue.Conditions.Length);

        Assert.True(ConditionCatalogue.IsAllowed(new FactionInvitationEligibleCondition(), ConditionContext.Rule));
        Assert.False(ConditionCatalogue.IsAllowed(new FactionInvitationEligibleCondition(), ConditionContext.Dialogue));
        foreach (var condition in samples.Where(condition => condition is not FactionInvitationEligibleCondition))
        {
            Assert.True(ConditionCatalogue.IsAllowed(condition, ConditionContext.Dialogue));
            Assert.True(ConditionCatalogue.IsAllowed(condition, ConditionContext.Rule));
        }
    }

    [Fact]
    public void EventRuleMatcher_EvaluatesAllFilterOperatorsValuesAndComparisons()
    {
        Assert.True(Matches(Trigger("HackCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true))),
            new HackCompleted(1, "n00dles", true, 10m, 3d, 1d)));
        Assert.False(Matches(Trigger("HackCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true))),
            new HackCompleted(1, "n00dles", false, 0m, 5d, 0.1d)));
        Assert.True(Matches(Trigger("HackCompleted", Filter("succeeded", RuleFilterOperator.NotEquals, Boolean(false))),
            new HackCompleted(1, "n00dles", true, 10m, 3d, 1d)));

        Assert.True(Matches(Trigger("ServersDiscovered", Filter("servers.length", RuleFilterOperator.GreaterThan, Number(0))),
            new ServersDiscovered(["n00dles"])));
        Assert.False(Matches(Trigger("ServersDiscovered", Filter("servers.length", RuleFilterOperator.GreaterThan, Number(0))),
            new ServersDiscovered([])));
        Assert.True(Matches(Trigger("ScriptStarted", Filter("threads", RuleFilterOperator.GreaterThanOrEqual, Number(2))),
            new ScriptStarted(0, "home", "a.cs", 2, 0d)));
        Assert.True(Matches(Trigger("ScriptStarted", Filter("threads", RuleFilterOperator.LessThan, Number(2))),
            new ScriptStarted(0, "home", "a.cs", 1, 0d)));
        Assert.True(Matches(Trigger("ScriptStarted", Filter("threads", RuleFilterOperator.LessThanOrEqual, Number(1))),
            new ScriptStarted(0, "home", "a.cs", 1, 0d)));

        var targetIn = Trigger(
            "ActivityStarted",
            Filter("target", RuleFilterOperator.In, values: [String("study"), String("training"), String("companyWork")]));
        Assert.True(Matches(targetIn, new ActivityStarted(new ActivityTarget.Study("algorithms", "rotham"), ActivityMode.Focused)));
        Assert.False(Matches(targetIn, new ActivityStarted(new ActivityTarget.Crime("mug"), ActivityMode.Focused)));

        var ordinal = Trigger("FileRead", Filter("hostname", RuleFilterOperator.Equals, String("N00DLES")));
        Assert.False(Matches(ordinal, new FileRead("n00dles", "readme.txt")));

        var ignoreCase = Trigger(
            "FileRead",
            Filter("hostname", RuleFilterOperator.Equals, String("N00DLES"), RuleStringComparison.OrdinalIgnoreCase),
            Filter("path", RuleFilterOperator.Equals, String("README.TXT"), RuleStringComparison.OrdinalIgnoreCase));
        Assert.True(Matches(ignoreCase, new FileRead("n00dles", "readme.txt")));
        Assert.True(Matches(
            Trigger("FileRead", Filter("hostname", RuleFilterOperator.Equals, String("n00dles"))),
            new FileRead("n00dles", "readme.txt")));

        Assert.True(Matches(Trigger("CrimeCompleted", Filter("moneyAwarded", RuleFilterOperator.In, values: [Number(10), Number(20)])),
            new CrimeCompleted("mug", true, 20m, TestContent.HackingRates(1d))));
    }

    [Fact]
    public void EventRuleMatcher_MultipleTriggersUseOrAndFiltersUseAnd()
    {
        var rule = Rule(
            "test.multi",
            [

                Trigger(
                    "FileRead",
                    Filter("hostname", RuleFilterOperator.Equals, String("home")),
                    Filter("path", RuleFilterOperator.Equals, String("readme.txt"))),
                Trigger("StatusInspected")
            ]);

        Assert.True(EventRuleMatcher.Matches(rule, new FileRead("home", "readme.txt")));
        Assert.False(EventRuleMatcher.Matches(rule, new FileRead("home", "other.txt")));
        Assert.False(EventRuleMatcher.Matches(rule, new FileRead("n00dles", "readme.txt")));
        Assert.True(EventRuleMatcher.Matches(rule, new StatusInspected()));
        Assert.False(EventRuleMatcher.Matches(rule, new ScriptStarted(0, "home", "a.cs", 1, 0d)));
    }

    [Fact]
    public void GameContent_ValidateRules_RejectsInvalidDefinitions()
    {
        var invalidRules = new (EventRuleDefinition Rule, string Expected)[]
        {
            (Rule("test.unknown-event", [Trigger("MissingEvent")]), "unknown event 'MissingEvent'"),
            (Rule("test.unknown-property", [Trigger("HackCompleted", Filter("missing", RuleFilterOperator.Equals, Boolean(true)))]),
                "unknown filter property 'missing'"),
            (Rule("test.bad-operator", [Trigger("HackCompleted", Filter("succeeded", RuleFilterOperator.GreaterThan, Number(1)))]),
                "unsupported operator"),
            (Rule("test.bad-value", [Trigger("HackCompleted", Filter("succeeded", RuleFilterOperator.Equals, String("true")))]),
                "incompatible with property 'succeeded'"),
            (Rule("test.bad-enum", [Trigger("ActivityStarted", Filter("target", RuleFilterOperator.Equals, String("sleep")))]),
                "not allowed for property 'target'"),
            (Rule("test.in-value", [Trigger("ActivityStarted", Filter("target", RuleFilterOperator.In, String("study")))]),
                "must use 'values'"),
            (Rule("test.in-empty", [Trigger("ActivityStarted", Filter("target", RuleFilterOperator.In, values: []))]),
                "requires at least one value"),
            (Rule("test.compare-bool", [Trigger("HackCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true), RuleStringComparison.OrdinalIgnoreCase))]),
                "cannot specify a comparison"),
            (Rule("test.bad-effect", [Trigger("StatusInspected")], Effects: [new GrantUnlockEffect("missing.unlock")]),
                "unknown unlock 'missing.unlock'"),
            (Rule("test.bad-entry", [Trigger("StatusInspected")], Effects: [new LogEntryEffect("missing.entry")]),
                "unknown narrative entry 'missing.entry'"),
            (Rule("test.bad-discovery", [Trigger("StatusInspected")], Effects: [new RecordDiscoveryEffect("missing.discovery")]),
                "unknown discovery 'missing.discovery'"),
            (Rule("test.bad-dialogue", [Trigger("StatusInspected")], Effects: [new QueueDialogueSceneEffect("missing.dialogue")]),
                "unknown dialogue entry 'missing.dialogue'"),
            (Rule("test.bad-condition", [Trigger("StatusInspected")], new DialogueEntryCompletedCondition("missing.dialogue")),
                "unknown dialogue entry 'missing.dialogue'")
        };

        foreach (var (rule, expected) in invalidRules)
        {
            var content = TestContent.Starter with
            {
                Rules = [.. TestContent.Starter.Rules, rule]
            };
            var exception = Assert.Throws<ArgumentException>(() => content.Validate());
            Assert.Contains(expected, exception.Message, StringComparison.OrdinalIgnoreCase);
        }

        var duplicate = Rule("test.duplicate", [Trigger("StatusInspected")]);
        var duplicateContent = TestContent.Starter with
        {
            Rules = [.. TestContent.Starter.Rules, duplicate, duplicate]
        };
        var duplicateException = Assert.Throws<ArgumentException>(() => duplicateContent.Validate());
        Assert.Contains("Duplicate rule ID 'test.duplicate'", duplicateException.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GameContent_ValidateRules_EnforcesConditionContexts()
    {
        var factionRule = Rule(
            "test.faction-requirement",
            [Trigger("StatusInspected")],
            Requirements: new FactionInvitationEligibleCondition());
        (TestContent.Starter with
        {
            Rules = [.. TestContent.Starter.Rules, factionRule]
        }).Validate();

        var badRule = Rule(
            "test.faction-rule-condition",
            [Trigger("StatusInspected")],
            Requirements: new AllOfCondition([new FactionInvitationEligibleCondition()]));
        var invalidDialogue = new DialogueEntryDefinition(
            "topic.faction-condition",
            "Faction condition",
            "topic.faction-condition.root",
            [new DialogueNodeDefinition("topic.faction-condition.root", "Text", [], [])],
            DialogueEntryKind.Topic,
            "Act",
            "Category",
            new FactionInvitationEligibleCondition());
        var content = TestContent.Starter with
        {
            Rules = [.. TestContent.Starter.Rules, badRule],
            Dialogues = [.. TestContent.Starter.Dialogues, invalidDialogue]
        };
        var exception = Assert.Throws<ArgumentException>(() => content.Validate());
        Assert.Contains("not allowed in Dialogue context", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GameContent_Validate_MilestoneIdsComeFromLoadedRules()
    {
        var dialogue = new DialogueEntryDefinition(
            "topic.custom-milestone",
            "Custom milestone",
            "topic.custom-milestone.root",
            [new DialogueNodeDefinition("topic.custom-milestone.root", "Text", [], [])],
            DialogueEntryKind.Topic,
            "Act",
            "Category",
            new MilestoneCompletedCondition("custom.milestone"));
        var milestone = Rule(
            "custom.milestone",
            [Trigger("StatusInspected")],
            Milestone: true);
        var valid = TestContent.Starter with
        {
            Rules = [.. TestContent.Starter.Rules, milestone],
            Dialogues = [.. TestContent.Starter.Dialogues, dialogue]
        };

        valid.Validate();
        Assert.Contains("custom.milestone", valid.MilestoneIds);

        var invalid = valid with { Rules = [.. TestContent.Starter.Rules] };
        var exception = Assert.Throws<ArgumentException>(() => invalid.Validate());
        Assert.Contains("unknown milestone 'custom.milestone'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RuleProcessor_RunsMatchingRulesInAuthoredOrderAndOnceForNonRepeatable()
    {
        var content = TestContent.Starter with
        {
            Dialogues = [],
            Rules =
            [
                Rule(
                    "test.first",
                    [Trigger("StatusInspected")],
                    Effects: [new GrantUnlockEffect(UnlockIds.NetworkScan)]),
                Rule(
                    "test.second",
                    [Trigger("StatusInspected")],
                    Effects: [new GrantUnlockEffect(UnlockIds.NetworkAnalyze)])
            ]
        };
        var engine = TestGame.CreateEngine(TestSetup.Starter with
        {
            Mode = GameMode.Tutorial,
            Content = content
        });
        engine.Commit();

        Assert.True(engine.ExecuteCommand(new RecordStatusInspectedCommand(), Actor.Terminal).IsSuccess);
        var first = engine.Commit();
        Assert.Collection(
            first.Events,
            item => Assert.IsType<StatusInspected>(item),
            item => Assert.Equal("test.first", Assert.IsType<RuleApplied>(item).RuleId),
            item => Assert.Equal(UnlockIds.NetworkScan, Assert.IsType<UnlockGranted>(item).UnlockId),
            item => Assert.Equal("test.second", Assert.IsType<RuleApplied>(item).RuleId),
            item => Assert.Equal(UnlockIds.NetworkAnalyze, Assert.IsType<UnlockGranted>(item).UnlockId));

        Assert.True(engine.ExecuteCommand(new RecordStatusInspectedCommand(), Actor.Terminal).IsSuccess);
        var second = engine.Commit();
        Assert.IsType<StatusInspected>(Assert.Single(second.Events));
    }

    [Fact]
    public void RuleProcessor_RepeatableRequirementReplacesGlobalFactionGuard()
    {
        var unrestricted = Rule(
            "test.repeatable",
            [Trigger("StatusInspected")],
            Effects: [new GrantUnlockEffect(UnlockIds.NetworkScan)],
            Repeatable: true);
        var gated = Rule(
            "test.gated",
            [Trigger("MoneyEarned")],
            Requirements: new FactionInvitationEligibleCondition(),
            Effects: [new GrantUnlockEffect(UnlockIds.NetworkAnalyze)],
            Repeatable: true);
        var noEligibleFactions = TestContent.Starter.Factions
            .Select(faction => faction.Id == GameContent.TestLabFactionId
                ? faction with { Requirements = TestContent.Requirements(hacking: 999) }
                : faction)
            .ToImmutableArray();
        var noFactions = TestContent.Starter with
        {
            Dialogues = [],
            Factions = noEligibleFactions,
            Rules = [unrestricted, gated]
        };
        var noFactionEngine = TestGame.CreateEngine(TestSetup.Starter with
        {
            Mode = GameMode.Tutorial,
            Content = noFactions
        });
        noFactionEngine.Commit();

        Assert.True(noFactionEngine.ExecuteCommand(new RecordStatusInspectedCommand(), Actor.Terminal).IsSuccess);
        var noFactionEvents = noFactionEngine.Commit().Events;
        Assert.Contains(noFactionEvents, gameEvent => gameEvent is RuleApplied { RuleId: "test.repeatable" });
        Assert.True(noFactionEngine.ExecuteCommand(new RecordStatusInspectedCommand(), Actor.Terminal).IsSuccess);
        var repeatedEvents = noFactionEngine.Commit().Events;
        Assert.Contains(repeatedEvents, gameEvent => gameEvent is RuleApplied { RuleId: "test.repeatable" });
        TestGame.ExecuteSuccess(noFactionEngine, new EarnMoneyCommand(100m, "test"), Actor.System);
        Assert.DoesNotContain(
            noFactionEngine.Commit().Events,
            gameEvent => gameEvent is RuleApplied { RuleId: "test.gated" });

        var eligibleContent = noFactions with { Factions = TestContent.Starter.Factions };
        var eligibleEngine = TestGame.CreateEngine(TestSetup.Starter with
        {
            Mode = GameMode.Tutorial,
            Content = eligibleContent
        });
        eligibleEngine.Commit();
        TestGame.ExecuteSuccess(eligibleEngine, new SetHackingLevelCommand(3), Actor.System);
        eligibleEngine.Commit();
        TestGame.ExecuteSuccess(eligibleEngine, new EarnMoneyCommand(5_000m, "test"), Actor.System);
        Assert.Contains(
            eligibleEngine.Commit().Events,
            gameEvent => gameEvent is RuleApplied { RuleId: "test.gated" });
    }

    [Fact]
    public void ApplyRuleCommand_UsesLoadedRulesWithoutTriggerMatching()
    {
        var rule = Rule(
            "test.applied",
            [Trigger("ServersDiscovered")],
            Effects: [new GrantUnlockEffect(UnlockIds.NetworkScan)]);
        var content = TestContent.Starter with
        {
            Dialogues = [],
            Rules = [rule]
        };
        var engine = TestGame.CreateEngine(TestSetup.Starter with
        {
            Mode = GameMode.Tutorial,
            Content = content
        });
        engine.Commit();

        var missing = engine.ExecuteCommand(
            new ApplyRuleCommand(TestRuleIds.ReadHardwareAdvertId, new StatusInspected()),
            Actor.System);
        Assert.False(missing.IsSuccess);
        Assert.Equal("rule-not-found", missing.RejectionCode);

        var applied = engine.ExecuteCommand(new ApplyRuleCommand("test.applied", new StatusInspected()), Actor.System);
        Assert.True(applied.IsSuccess, applied.Message);
        Assert.True(applied.Value);
        var publication = engine.Commit();
        Assert.Contains(publication.Events, gameEvent => gameEvent is RuleApplied { RuleId: "test.applied" });
        Assert.Contains(publication.View.Unlocks.Unlocked, unlockId => unlockId == UnlockIds.NetworkScan);
    }

    private static void AssertProperties(string eventId, params string[] expected)
    {
        var eventDefinition = EventCatalogue.FindEvent(eventId);
        Assert.NotNull(eventDefinition);
        Assert.Equal(expected, eventDefinition!.Properties.Select(property => property.Name).ToArray());
    }

    private static bool Matches(EventTriggerDefinition trigger, GameEvent gameEvent) =>
        EventRuleMatcher.Matches(trigger, gameEvent);

    private static EventRuleDefinition Rule(
        string id,
        ImmutableArray<EventTriggerDefinition> triggers,
        NarrativeCondition? Requirements = null,
        ImmutableArray<RuleEffect>? Effects = null,
        bool Milestone = false,
        Lifetime Lifetime = Lifetime.Run,
        bool Repeatable = false,
        bool TutorialOnly = false) =>
        new(
            id,
            Milestone,
            triggers,
            Requirements,
            Effects ?? [],
            Lifetime,
            Repeatable,
            TutorialOnly);

    private static EventTriggerDefinition Trigger(string eventId, params EventFilterDefinition[] filters) =>
        new(eventId, [.. filters]);

    private static EventFilterDefinition Filter(
        string property,
        RuleFilterOperator @operator,
        RuleFilterValue value,
        RuleStringComparison? comparison = null) =>
        new(property, @operator, value, Comparison: comparison);

    private static EventFilterDefinition Filter(
        string property,
        RuleFilterOperator @operator,
        ImmutableArray<RuleFilterValue> values) =>
        new(property, @operator, Value: null, values);

    private static RuleFilterValue Boolean(bool value) => new RuleBooleanFilterValue(value);

    private static RuleFilterValue Number(decimal value) => new RuleNumberFilterValue(value);

    private static RuleFilterValue String(string value) => new RuleStringFilterValue(value);
}
