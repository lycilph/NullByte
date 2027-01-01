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
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Presentation.Content;
using NullByte.Presentation.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Content;

public sealed class EventRuleParityTests
{
    private static readonly GameLoopOptions LoopOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 1,
        MaxBatchSize = 32
    };

    private static readonly string[] ExpectedRuleIds =
    [
        TestRuleIds.StatusUsed,
        TestRuleIds.NetworkFirstScan,
        TestRuleIds.NetworkFirstAnalysis,
        TestRuleIds.NetworkFirstConnection,
        TestRuleIds.NetworkFirstRoot,
        TestRuleIds.NetworkFirstHack,
        TestRuleIds.FilesFirstCreated,
        TestRuleIds.ExpansionFirstScript,
        TestRuleIds.ExpansionFirstBotnetNode,
        TestRuleIds.ExpansionFirstCloudServer,
        TestRuleIds.ActivitiesFirstStudy,
        TestRuleIds.ActivitiesFirstTraining,
        TestRuleIds.ActivitiesFirstWork,
        TestRuleIds.ActivitiesFirstCrime,
        TestRuleIds.ExpansionFirstBackdoor,
        TestRuleIds.HostControlsEntryId,
        TestRuleIds.NetworkDiscoveredEntryId,
        TestRuleIds.NetworkAnalyzedEntryId,
        TestRuleIds.NetworkConnectedEntryId,
        TestRuleIds.RootAccessEntryId,
        TestRuleIds.FirstExternalActionEntryId,
        TestRuleIds.BackdoorInstalledEntryId,
        TestRuleIds.CloudServerPurchasedEntryId,
        TestRuleIds.FileCreatedEntryId,
        TestRuleIds.BotnetNodePurchasedEntryId,
        TestRuleIds.ActivityStartedEntryId,
        TestRuleIds.CrimeCompletedEntryId,
        TestRuleIds.ScriptStartedEntryId,
        TestRuleIds.ReadHardwareAdvertId,
        TestRuleIds.HardwarePurchasedId,
        TestRuleIds.EvaluateFactionInvitationsId
    ];

    [Fact]
    public void CheckedInPack_LoadsAllMigratedRulesInAuthoredOrder()
    {
        var content = new ContentLoader().LoadDefault().Content;

        Assert.Equal(ExpectedRuleIds, content.Rules.Select(rule => rule.Id).ToArray());
        Assert.Equal(TestRuleIds.All, content.MilestoneIds);
        Assert.Equal(TestRuleIds.All, content.Rules.Where(rule => rule.Milestone).Select(rule => rule.Id));

        var factionRule = content.FindRule(TestRuleIds.EvaluateFactionInvitationsId)!;
        Assert.True(factionRule.Repeatable);
        Assert.False(factionRule.TutorialOnly);
        Assert.Equal(Lifetime.Run, factionRule.Lifetime);
        Assert.IsType<FactionInvitationEligibleCondition>(factionRule.Requirements);
        Assert.Equal(
            [
                "SkillLevelGained",
                "MoneyEarned",
                "HackCompleted",
                "AugmentationInstalled",
                "PrestigeCompleted",
                "CompanyHired",
                "CompanyPromoted",
                "CrimeCompleted"
            ],
            factionRule.Triggers.Select(trigger => trigger.Event).ToArray());
        Assert.IsType<EvaluateFactionInvitationsEffect>(Assert.Single(factionRule.Effects));

        var hardwareRule = content.FindRule(TestRuleIds.ReadHardwareAdvertId)!;
        Assert.Equal(Lifetime.Permanent, hardwareRule.Lifetime);
        Assert.False(hardwareRule.Milestone);
        Assert.Collection(
            hardwareRule.Effects,
            effect => Assert.Equal(UnlockIds.HardwareCommand, Assert.IsType<GrantUnlockEffect>(effect).UnlockId),
            effect => Assert.Equal(GameContent.HardwareAdvertEntryId, Assert.IsType<LogEntryEffect>(effect).EntryId));
    }

    [Fact]
    public void CheckedInRules_FilterPayloadsUseLegacyOperatorsComparisonsAndMultiValueMembership()
    {
        var content = new ContentLoader().LoadDefault().Content;
        const string activityRule = TestRuleIds.ActivityStartedEntryId;
        const string milestoneScript = TestRuleIds.ExpansionFirstScript;

        Assert.True(Matches(content, TestRuleIds.NetworkFirstScan, new ServersDiscovered(["n00dles"])));
        Assert.False(Matches(content, TestRuleIds.NetworkFirstScan, new ServersDiscovered([])));
        Assert.True(Matches(content, TestRuleIds.NetworkDiscoveredEntryId, new ServersDiscovered(["n00dles"])));
        Assert.False(Matches(content, TestRuleIds.NetworkDiscoveredEntryId, new ServersDiscovered([])));

        Assert.True(Matches(content, TestRuleIds.NetworkFirstHack, new HackCompleted(1, "n00dles", true, 1m, 1d, 1d)));
        Assert.False(Matches(content, TestRuleIds.NetworkFirstHack, new HackCompleted(1, "n00dles", false, 0m, 2d, 0.1d)));
        Assert.True(Matches(content, TestRuleIds.FirstExternalActionEntryId, new HackCompleted(1, "n00dles", true, 1m, 1d, 1d)));
        Assert.False(Matches(content, TestRuleIds.FirstExternalActionEntryId, new HackCompleted(1, "n00dles", false, 0m, 2d, 0.1d)));

        Assert.True(Matches(content, TestRuleIds.FilesFirstCreated, new FileCreated("home", "a.txt", false)));
        Assert.False(Matches(content, TestRuleIds.FilesFirstCreated, new FileCreated("home", "dir", true)));
        Assert.True(Matches(content, TestRuleIds.FileCreatedEntryId, new FileCreated("home", "a.txt", false)));
        Assert.False(Matches(content, TestRuleIds.FileCreatedEntryId, new FileCreated("home", "dir", true)));

        Assert.True(Matches(content, TestRuleIds.ActivitiesFirstStudy, ActivityStarted(new ActivityTarget.Study("algorithms", "rothman"))));
        Assert.False(Matches(content, TestRuleIds.ActivitiesFirstStudy, ActivityStarted(new ActivityTarget.Training("strength", "gym"))));
        Assert.True(Matches(content, TestRuleIds.ActivitiesFirstTraining, ActivityStarted(new ActivityTarget.Training("strength", "gym"))));
        Assert.True(Matches(content, TestRuleIds.ActivitiesFirstWork, ActivityStarted(new ActivityTarget.CompanyWork("omnitech", "software", "intern"))));
        Assert.True(Matches(content, activityRule, ActivityStarted(new ActivityTarget.Study("algorithms", "rothman"))));
        Assert.True(Matches(content, activityRule, ActivityStarted(new ActivityTarget.Training("strength", "gym"))));
        Assert.True(Matches(content, activityRule, ActivityStarted(new ActivityTarget.CompanyWork("omnitech", "software", "intern"))));
        Assert.False(Matches(content, activityRule, ActivityStarted(new ActivityTarget.FactionWork("test-lab", FactionWorkKind.Hacking))));
        Assert.False(Matches(content, activityRule, ActivityStarted(new ActivityTarget.Crime("mug"))));

        Assert.True(Matches(content, TestRuleIds.ActivitiesFirstCrime, new CrimeCompleted("mug", true, 1m, TestContentRates())));
        Assert.False(Matches(content, TestRuleIds.ActivitiesFirstCrime, new CrimeCompleted("mug", false, 0m, TestContentRates())));
        Assert.True(Matches(content, TestRuleIds.CrimeCompletedEntryId, new CrimeCompleted("mug", true, 1m, TestContentRates())));
        Assert.False(Matches(content, TestRuleIds.CrimeCompletedEntryId, new CrimeCompleted("mug", false, 0m, TestContentRates())));

        Assert.True(Matches(
            content,
            TestRuleIds.ReadHardwareAdvertId,
            new FileRead("N00DLES", "ADVERT/NEW-CYBERDECK.MSG")));
        Assert.True(Matches(
            content,
            TestRuleIds.ReadHardwareAdvertId,
            new FileRead("n00dles", "advert/new-cyberdeck.msg")));
        Assert.False(Matches(
            content,
            TestRuleIds.ReadHardwareAdvertId,
            new FileRead("home", "advert/new-cyberdeck.msg")));
        Assert.False(Matches(
            content,
            TestRuleIds.ReadHardwareAdvertId,
            new FileRead("n00dles", "advert/other.msg")));

        foreach (var matchingEvent in FactionTriggerEvents())
            Assert.True(Matches(content, TestRuleIds.EvaluateFactionInvitationsId, matchingEvent));
        Assert.False(Matches(
            content,
            TestRuleIds.EvaluateFactionInvitationsId,
            new HackCompleted(1, "n00dles", false, 0m, 2d, 0.1d)));
        Assert.False(Matches(content, TestRuleIds.EvaluateFactionInvitationsId, new FileRead("home", "readme.txt")));

        Assert.True(Matches(content, milestoneScript, new ScriptStarted(0, "home", "a.cs", 1, 0d)));
        Assert.True(Matches(content, TestRuleIds.ScriptStartedEntryId, new ScriptStarted(0, "home", "a.cs", 1, 0d)));
    }

    [Fact]
    public void Tutorial_Status_AppliesMilestoneAndNarrativeInAuthoredOrderOnceAndRestoresCompletion()
    {
        var setup = LoadedPack();
        var engine = CreateEngine(setup);
        engine.Commit();

        Assert.True(engine.ExecuteCommand(new RecordStatusInspectedCommand(), Actor.Terminal).IsSuccess);
        var first = engine.Commit();
        Assert.Collection(
            first.Events,
            item => Assert.IsType<StatusInspected>(item),
            item =>
            {
                var applied = Assert.IsType<RuleApplied>(item);
                Assert.Equal(TestRuleIds.StatusUsed, applied.RuleId);
                Assert.Equal(Lifetime.Run, applied.Lifetime);
            },
            item => Assert.Equal(UnlockIds.HostControls, Assert.IsType<UnlockGranted>(item).UnlockId),
            item => Assert.Equal(UnlockIds.NetworkScan, Assert.IsType<UnlockGranted>(item).UnlockId),
            item => Assert.Equal(UnlockIds.PlayerProfile, Assert.IsType<UnlockGranted>(item).UnlockId),
            item => Assert.Equal(TestRuleIds.HostControlsEntryId, Assert.IsType<RuleApplied>(item).RuleId),
            item =>
            {
                var added = Assert.IsType<NarrativeEntryAdded>(item);
                Assert.Equal(TestRuleIds.HostControlsEntryId, added.DefinitionId);
                Assert.Equal(Lifetime.Run, added.Lifetime);
                Assert.StartsWith("Status inspection complete.", added.Text, StringComparison.Ordinal);
            });

        Assert.True(engine.ExecuteCommand(new RecordStatusInspectedCommand(), Actor.Terminal).IsSuccess);
        Assert.IsType<StatusInspected>(Assert.Single(engine.Commit().Events));

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Contains(TestRuleIds.StatusUsed, snapshot.Chronicle.RunCompletedRules);
        Assert.Contains(TestRuleIds.HostControlsEntryId, snapshot.Chronicle.RunCompletedRules);

        var restored = new GameEngine(LoopOptions, setup, snapshot);
        restored.Commit();
        Assert.True(restored.ExecuteCommand(new RecordStatusInspectedCommand(), Actor.Terminal).IsSuccess);
        Assert.IsType<StatusInspected>(Assert.Single(restored.Commit().Events));
    }

    [Fact]
    public void Tutorial_FirstScript_EmitsUnlocksNarrativeAndSceneInLegacyOrder()
    {
        var engine = CreateEngine(LoadedPack());
        engine.Commit();

        Assert.True(engine.ExecuteCommand(
            new RecordScriptStartedCommand("home", "scripts/hello.cs", 1, 0d),
            Actor.Terminal).IsSuccess);
        var publication = engine.Commit();

        var expectedEvents = new List<Action<GameEvent>>
        {
            item => Assert.IsType<ScriptStarted>(item),
            item => Assert.Equal(TestRuleIds.ExpansionFirstScript, Assert.IsType<RuleApplied>(item).RuleId)
        };
        string[] unlocks =
        [
            UnlockIds.ScriptsInspect,
            UnlockIds.ScriptsControl,
            UnlockIds.BotnetInspect,
            UnlockIds.BotnetPurchase,
            UnlockIds.BotnetUpgrade,
            UnlockIds.ActivitiesLearn,
            UnlockIds.ActivitiesWork,
            UnlockIds.ActivitiesCrime,
            UnlockIds.ActivitiesManage,
            UnlockIds.SystemDialog
        ];
        expectedEvents.AddRange(unlocks.Select(unlockId => (Action<GameEvent>)(item =>
            Assert.Equal(unlockId, Assert.IsType<UnlockGranted>(item).UnlockId))));
        expectedEvents.Add(item => Assert.Equal(TestRuleIds.ScriptStartedEntryId, Assert.IsType<RuleApplied>(item).RuleId));
        expectedEvents.Add(item =>
        {
            var added = Assert.IsType<NarrativeEntryAdded>(item);
            Assert.Equal(TestRuleIds.ScriptStartedEntryId, added.DefinitionId);
            Assert.Equal(Lifetime.Run, added.Lifetime);
            Assert.Equal(
                "Script launched: scripts/hello.cs\n\nHost: home\nThreads: 1\nRAM: 0 GB",
                added.Text);
        });
        expectedEvents.Add(item =>
        {
            var queued = Assert.IsType<DialogueSceneQueued>(item);
            Assert.Equal("scene.baseline", queued.EntryId);
            Assert.Equal("I have a query regarding the new process.\n\nUse: system", queued.PendingNotice);
        });

        var events = publication.Events.ToArray();
        Assert.Equal(expectedEvents.Count, events.Length);
        for (var index = 0; index < expectedEvents.Count; index++)
            expectedEvents[index](events[index]);
    }

    [Fact]
    public void Freeplay_SkipsTutorialOnlyRules()
    {
        var engine = CreateEngine(LoadedPack(GameMode.Freeplay));
        engine.Commit();

        Assert.True(engine.ExecuteCommand(new RecordStatusInspectedCommand(), Actor.Terminal).IsSuccess);
        Assert.IsType<StatusInspected>(Assert.Single(engine.Commit().Events));

        Assert.True(engine.ExecuteCommand(
            new RecordScriptStartedCommand("home", "scripts/hello.cs", 1, 0d),
            Actor.Terminal).IsSuccess);
        Assert.IsType<ScriptStarted>(Assert.Single(engine.Commit().Events));
        Assert.DoesNotContain(
            engine.ExecuteQuery(new GetSaveSnapshotQuery()).Chronicle.RunCompletedRules,
            ruleId => ruleId is TestRuleIds.StatusUsed or TestRuleIds.ExpansionFirstScript);
    }

    [Fact]
    public void HardwareRules_PermanentLifetimeUnlockAndEntriesMatchLegacyBehaviour()
    {
        var setup = UnlockedPack(GameMode.Tutorial, UnlockIds.HardwareCommand);
        var engine = CreateEngine(setup);
        engine.Commit();

        Assert.True(engine.ExecuteCommand(new ScanCommand(), Actor.Terminal).IsSuccess);
        engine.Commit();
        Assert.True(engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal).IsSuccess);
        engine.Commit();

        Assert.True(engine.ExecuteCommand(new ReadFileCommand(GameContent.HardwareAdvertPath), Actor.Terminal).IsSuccess);
        var readPublication = engine.Commit();
        Assert.Collection(
            readPublication.Events,
            item =>
            {
                var read = Assert.IsType<FileRead>(item);
                Assert.Equal(GameContent.HardwareAdvertHostname, read.Hostname);
                Assert.Equal(GameContent.HardwareAdvertPath, read.Path);
            },
            item => Assert.Equal(TestRuleIds.ReadHardwareAdvertId, Assert.IsType<RuleApplied>(item).RuleId),
            item =>
            {
                var granted = Assert.IsType<UnlockGranted>(item);
                Assert.Equal(UnlockIds.HardwareCommand, granted.UnlockId);
                Assert.Equal(Lifetime.Permanent, granted.Lifetime);
            },
            item =>
            {
                var added = Assert.IsType<NarrativeEntryAdded>(item);
                Assert.Equal(GameContent.HardwareAdvertEntryId, added.DefinitionId);
                Assert.Equal(Lifetime.Permanent, added.Lifetime);
            });
        Assert.Contains(UnlockIds.HardwareCommand, readPublication.View.Unlocks.Unlocked);

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Contains(TestRuleIds.ReadHardwareAdvertId, snapshot.Chronicle.PermanentCompletedRules);
        Assert.DoesNotContain(TestRuleIds.ReadHardwareAdvertId, snapshot.Chronicle.RunCompletedRules);

        Assert.True(engine.ExecuteCommand(new ReadFileCommand(GameContent.HardwareAdvertPath), Actor.Terminal).IsSuccess);
        Assert.IsType<FileRead>(Assert.Single(engine.Commit().Events));

        Assert.True(engine.ExecuteCommand(new EarnMoneyCommand(250_000m), Actor.System).IsSuccess);
        engine.Commit();
        Assert.True(engine.ExecuteCommand(
            new PurchaseHardwareCommand(GameContent.KestrelIxHardwareId),
            Actor.Terminal).IsSuccess);
        var purchasePublication = engine.Commit();
        Assert.Contains(
            purchasePublication.Events,
            item => item is RuleApplied { RuleId: TestRuleIds.HardwarePurchasedId, Lifetime: Lifetime.Permanent });
        Assert.Contains(
            purchasePublication.Events,
            item => item is NarrativeEntryAdded
            {
                DefinitionId: GameContent.HardwarePurchasedEntryId,
                Lifetime: Lifetime.Permanent
            });
        Assert.Contains(
            TestRuleIds.HardwarePurchasedId,
            engine.ExecuteQuery(new GetSaveSnapshotQuery()).Chronicle.PermanentCompletedRules);
    }

    [Fact]
    public void FactionInvitationRule_UsesRequirementForRepeatableGating()
    {
        var setup = LoadedPack();
        var state = new GameState(setup, GameMode.Tutorial);
        var events = new List<GameEvent>();
        var context = new GameContext(
            state,
            setup,
            new GameClock(TimeSpan.Zero, 1d, false),
            events.Add);
        var rule = setup.Content.FindRule(TestRuleIds.EvaluateFactionInvitationsId)!;

        var first = RuleExecutor.TryApply(
            context,
            rule,
            new MoneyEarned(1m, 1m, "test", Actor.System));
        Assert.True(first.IsSuccess);
        Assert.True(first.Value);
        Assert.Contains(events, item => item is RuleApplied { RuleId: TestRuleIds.EvaluateFactionInvitationsId });
        Assert.Contains(events, item => item is FactionInvited);

        events.Clear();
        var second = RuleExecutor.TryApply(
            context,
            rule,
            new MoneyEarned(1m, 2m, "test", Actor.System));
        Assert.True(second.IsSuccess);
        Assert.False(second.Value);
        Assert.Empty(events);
    }

    [Fact]
    public void ApplyRuleCommand_ResolvesLoadedCheckedInRuleWithoutTriggerMatching()
    {
        var setup = LoadedPack();
        var engine = CreateEngine(setup);
        engine.Commit();

        var applied = engine.ExecuteCommand(
            new ApplyRuleCommand(
                TestRuleIds.StatusUsed,
                new FileRead("home", "readme.txt")),
            Actor.System);
        Assert.True(applied.IsSuccess, applied.Message);
        Assert.True(applied.Value);
        var publication = engine.Commit();
        Assert.Contains(publication.Events, item => item is RuleApplied { RuleId: TestRuleIds.StatusUsed });
        Assert.Contains(publication.Events, item => item is UnlockGranted { UnlockId: UnlockIds.HostControls });
        Assert.Contains(publication.View.Unlocks.Unlocked, unlockId => unlockId == UnlockIds.HostControls);

        var missing = engine.ExecuteCommand(
            new ApplyRuleCommand("rules.missing", new StatusInspected()),
            Actor.System);
        Assert.False(missing.IsSuccess);
        Assert.Equal("rule-not-found", missing.RejectionCode);
    }

    [Fact]
    public void RuntimeEffectValidation_KeepsRejectionCodesAndOrdering()
    {
        var setup = LoadedPack();
        var baseRule = setup.Content.FindRule(TestRuleIds.HostControlsEntryId)!;
        var state = new GameState(setup, GameMode.Tutorial);
        var events = new List<GameEvent>();
        var context = new GameContext(
            state,
            setup,
            new GameClock(TimeSpan.Zero, 1d, false),
            events.Add);

        var cases = new (RuleEffect[] Effects, string Code)[]
        {
            ([new GrantUnlockEffect(" ")], "invalid-unlock-id"),
            ([new LogEntryEffect("missing.entry")], "narrative-entry-not-found"),
            ([new RecordDiscoveryEffect(" ")], "invalid-discovery-id"),
            ([new RecordDiscoveryEffect("missing.discovery")], "discovery-not-found"),
            ([new QueueDialogueSceneEffect(" ")], "invalid-dialogue-entry-id"),
            ([new QueueDialogueSceneEffect("missing.dialogue")], "dialogue-entry-not-found"),
            ([new GrantUnlockEffect(" "), new LogEntryEffect("missing.entry")], "invalid-unlock-id"),
            ([new LogEntryEffect("missing.entry"), new GrantUnlockEffect(" ")], "narrative-entry-not-found")
        };
        foreach (var (effects, code) in cases)
        {
            var validation = RuleExecutor.ValidateEffects(context, baseRule with { Effects = [.. effects] });
            Assert.False(validation.IsSuccess);
            Assert.Equal(code, validation.RejectionCode);
        }

        var invalidRule = baseRule with { Effects = [new LogEntryEffect("missing.entry")] };
        var result = RuleExecutor.TryApply(context, invalidRule, new StatusInspected());
        Assert.False(result.IsSuccess);
        Assert.Equal("narrative-entry-not-found", result.RejectionCode);
        Assert.False(context.Chronicle.IsCompleted(Lifetime.Run, invalidRule.Id));
        Assert.Empty(events);
    }

    private static GameSetup LoadedPack(GameMode mode = GameMode.Tutorial)
    {
        var setup = new ContentLoader().LoadDefault();
        return setup with
        {
            Mode = mode,
            RandomSeed = 0
        };
    }

    private static GameSetup UnlockedPack(GameMode mode, params string[] excludedUnlocks)
    {
        var setup = LoadedPack(mode);
        var excluded = excludedUnlocks.ToHashSet(StringComparer.Ordinal);
        return setup with
        {
            InitialUnlocks =
            [
                .. setup.Content.Unlocks
                    .Select(unlock => unlock.Id)
                    .Where(unlockId => !excluded.Contains(unlockId))
            ]
        };
    }

    private static GameEngine CreateEngine(GameSetup setup) => new(LoopOptions, setup);

    private static bool Matches(GameContent content, string ruleId, GameEvent gameEvent)
    {
        var rule = content.FindRule(ruleId);
        Assert.NotNull(rule);
        return EventRuleMatcher.Matches(rule!, gameEvent);
    }

    private static ActivityStarted ActivityStarted(ActivityTarget target) =>
        new(target, ActivityMode.Focused);

    private static ImmutableDictionary<string, double> TestContentRates() =>
        ImmutableDictionary<string, double>.Empty.Add(SkillIds.Hacking, 1d);

    private static GameEvent[] FactionTriggerEvents() =>
    [
        new SkillLevelGained(SkillIds.Hacking, 1, 2),
        new MoneyEarned(1m, 1m, "test", Actor.System),
        new HackCompleted(1, "n00dles", true, 1m, 1d, 1d),
        new AugmentationInstalled("test-augmentation", 1),
        new PrestigeCompleted(1),
        new CompanyHired("omnitech", "software", "intern"),
        new CompanyPromoted("omnitech", "software", "intern", "analyst"),
        new CrimeCompleted("mug", false, 0m, TestContentRates())
    ];
}
