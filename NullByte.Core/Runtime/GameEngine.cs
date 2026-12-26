using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

/// <summary>
/// Synchronous owner of mutable game state. All methods run on the game-owner thread
/// (in tests they may be driven directly with a manual clock).
/// </summary>
internal sealed partial class GameEngine
{
    private readonly GameLoopOptions options;
    private readonly GameSetup setup;
    private readonly TimeSpan maxAccumulatedTime;
    private readonly List<GameEvent> pendingEvents = [];
    private GameState state;

    private TimeSpan accumulatedTime;
    private TimeSpan elapsedTime;
    private long eventSequence;

    public GameEngine(GameLoopOptions options, GameSetup setup)
        : this(options, setup, null, false)
    {
    }

    internal GameEngine(GameLoopOptions options, GameSetup setup, GameSnapshot snapshot)
        : this(options, setup, snapshot, true)
    {
    }

    private GameEngine(GameLoopOptions options, GameSetup setup, GameSnapshot? snapshot, bool restore)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(setup);
        options.Validate();
        setup.Validate();
        this.options = options;
        this.setup = setup;
        maxAccumulatedTime = TimeSpan.FromTicks(options.FixedStep.Ticks * options.MaxStepsPerIteration);
        if (restore)
        {
            var restored = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
            state = new GameState(setup, restored);
            elapsedTime = restored.Clock.Elapsed;
        }
        else
        {
            state = RunReset.CreateFresh(setup).State;
        }
        Current = CreateView(state);
    }

    public GameView Current { get; private set; }

    public GameClock Clock => new(elapsedTime, state.Speed, state.IsPaused);

    internal TimeSpan? TimeUntilNextStep
    {
        get
        {
            if (state.IsPaused || state.Speed <= 0)
                return null;

            var remainingTicks = options.FixedStep.Ticks - accumulatedTime.Ticks;
            if (remainingTicks <= 0)
                return TimeSpan.Zero;

            return TimeSpan.FromTicks((long)Math.Ceiling(remainingTicks / state.Speed));
        }
    }

    internal CommandResult<TResult> ExecuteCommand<TResult>(ICommand<TResult> command, Actor actor)
    {
        ArgumentNullException.ThrowIfNull(command);

        return command switch
        {
            EarnMoneyCommand earnMoney => UnsafeTypeCast<TResult>(Handle(earnMoney, actor)),
            SetHackingLevelCommand setHackingLevel => UnsafeTypeCast<TResult>(Handle(setHackingLevel, actor)),
            ScanCommand scan => UnsafeTypeCast<TResult>(Handle(scan, actor)),
            ConnectCommand connect => UnsafeTypeCast<TResult>(Handle(connect, actor)),
            HomeCommand home => UnsafeTypeCast<TResult>(Handle(home, actor)),
            GrowCommand grow => UnsafeTypeCast<TResult>(Handle(grow, actor)),
            WeakenCommand weaken => UnsafeTypeCast<TResult>(Handle(weaken, actor)),
            BackdoorCommand backdoor => UnsafeTypeCast<TResult>(Handle(backdoor, actor)),
            AnalyzeCommand analyze => UnsafeTypeCast<TResult>(Handle(analyze, actor)),
            NukeCommand nuke => UnsafeTypeCast<TResult>(Handle(nuke, actor)),
            OpenServerPortCommand openPort => UnsafeTypeCast<TResult>(Handle(openPort, actor)),
            PurchaseProgramCommand purchaseProgram => UnsafeTypeCast<TResult>(Handle(purchaseProgram, actor)),
            HackCommand hack => UnsafeTypeCast<TResult>(Handle(hack, actor)),
            CancelOperationCommand cancel => UnsafeTypeCast<TResult>(Handle(cancel, actor)),
            CancelOwnedOperationsCommand cancelOwned => UnsafeTypeCast<TResult>(Handle(cancelOwned, actor)),
            SetSimulationSpeedCommand setSpeed => UnsafeTypeCast<TResult>(Handle(setSpeed, actor)),
            SetPausedCommand setPaused => UnsafeTypeCast<TResult>(Handle(setPaused, actor)),
            ChangeDirectoryCommand changeDirectory => UnsafeTypeCast<TResult>(Handle(changeDirectory, actor)),
            ReadFileCommand readFile => UnsafeTypeCast<TResult>(Handle(readFile, actor)),
            WriteFileCommand writeFile => UnsafeTypeCast<TResult>(Handle(writeFile, actor)),
            MakeDirectoryCommand makeDirectory => UnsafeTypeCast<TResult>(Handle(makeDirectory, actor)),
            DeletePathCommand deletePath => UnsafeTypeCast<TResult>(Handle(deletePath, actor)),
            ApplyRuleCommand applyRule => UnsafeTypeCast<TResult>(Handle(applyRule, actor)),
            MarkNarrativeSeenCommand markSeen => UnsafeTypeCast<TResult>(Handle(markSeen, actor)),
            ChooseDialogueReplyCommand chooseReply => UnsafeTypeCast<TResult>(Handle(chooseReply, actor)),
            CompleteDialogueEntryCommand completeDialogue => UnsafeTypeCast<TResult>(Handle(completeDialogue, actor)),
            StartStudyCommand startStudy => UnsafeTypeCast<TResult>(Handle(startStudy, actor)),
            StartCrimeCommand startCrime => UnsafeTypeCast<TResult>(Handle(startCrime, actor)),
            StopActivityCommand stopActivity => UnsafeTypeCast<TResult>(Handle(stopActivity, actor)),
            SetActivityModeCommand setActivityMode => UnsafeTypeCast<TResult>(Handle(setActivityMode, actor)),
            ApplyForCompanyCommand applyForCompany => UnsafeTypeCast<TResult>(Handle(applyForCompany, actor)),
            StartCompanyWorkCommand startCompanyWork => UnsafeTypeCast<TResult>(Handle(startCompanyWork, actor)),
            JoinFactionCommand joinFaction => UnsafeTypeCast<TResult>(Handle(joinFaction, actor)),
            StartFactionWorkCommand startFactionWork => UnsafeTypeCast<TResult>(Handle(startFactionWork, actor)),
            PurchaseAugmentationCommand purchaseAugmentation => UnsafeTypeCast<TResult>(Handle(purchaseAugmentation, actor)),
            InstallAugmentationsCommand installAugmentations => UnsafeTypeCast<TResult>(Handle(installAugmentations, actor)),
            PurchaseHardwareCommand purchaseHardware => UnsafeTypeCast<TResult>(Handle(purchaseHardware, actor)),
            PurchaseBotnetNodeCommand purchaseNode => UnsafeTypeCast<TResult>(Handle(purchaseNode, actor)),
            UpgradeBotnetNodeCommand upgradeNode => UnsafeTypeCast<TResult>(Handle(upgradeNode, actor)),
            _ => CommandResult<TResult>.Failed($"No handler is registered for command '{command.GetType().Name}'.")
        };
    }

    internal TResult ExecuteQuery<TResult>(IQuery<TResult> query)
    {
        ArgumentNullException.ThrowIfNull(query);

        return query switch
        {
            GetMoneyQuery getMoney => UnsafeQueryCast<TResult>(Handle(getMoney)),
            GetJournalGuideQuery journalGuide => UnsafeQueryCast<TResult>(Handle(journalGuide)),
            GetPlayerProfileQuery playerProfile => UnsafeQueryCast<TResult>(Handle(playerProfile)),
            GetNetworkOverviewQuery networkOverview => UnsafeQueryCast<TResult>(Handle(networkOverview)),
            GetServerDetailsQuery serverDetails => UnsafeQueryCast<TResult>(Handle(serverDetails)),
            GetDirectoryListingQuery directoryListing => UnsafeQueryCast<TResult>(Handle(directoryListing)),
            GetFileContentQuery fileContent => UnsafeQueryCast<TResult>(Handle(fileContent)),
            GetActivityCatalogQuery activityCatalog => UnsafeQueryCast<TResult>(Handle(activityCatalog)),
            GetFactionsQuery factions => UnsafeQueryCast<TResult>(Handle(factions)),
            GetAugmentationCatalogQuery augmentationCatalog => UnsafeQueryCast<TResult>(Handle(augmentationCatalog)),
            GetHardwareCatalogQuery hardwareCatalog => UnsafeQueryCast<TResult>(Handle(hardwareCatalog)),
            GetProgramCatalogQuery programCatalog => UnsafeQueryCast<TResult>(Handle(programCatalog)),
            GetBotnetQuery botnet => UnsafeQueryCast<TResult>(Handle(botnet)),
            GetSaveSnapshotQuery saveSnapshot => UnsafeQueryCast<TResult>(Handle(saveSnapshot)),
            _ => throw new NotSupportedException($"No handler is registered for query '{query.GetType().Name}'.")
        };
    }

    /// <summary>Accumulates real elapsed time and advances due fixed steps.</summary>
    internal int Advance(TimeSpan realElapsed)
    {
        if (realElapsed <= TimeSpan.Zero || state.IsPaused || state.Speed <= 0)
            return 0;

        var scaled = Math.Min(realElapsed.Ticks * state.Speed, maxAccumulatedTime.Ticks);
        var scaledTicks = (long)Math.Round(scaled, MidpointRounding.AwayFromZero);
        if (scaledTicks <= 0)
            return 0;

        accumulatedTime += TimeSpan.FromTicks(scaledTicks);
        if (accumulatedTime > maxAccumulatedTime)
            accumulatedTime = maxAccumulatedTime;

        var steps = 0;
        while (accumulatedTime >= options.FixedStep && steps < options.MaxStepsPerIteration)
        {
            accumulatedTime -= options.FixedStep;
            elapsedTime += options.FixedStep;
            AdvanceSimulation(options.FixedStep);
            steps++;
        }

        return steps;
    }

    /// <summary>
    /// Builds the immutable publication for the current state, stamping event sequence
    /// numbers once at the publication boundary.
    /// </summary>
    internal GamePublication Commit()
    {
        var events = ImmutableArray.CreateBuilder<GameEvent>(pendingEvents.Count);
        foreach (var pending in pendingEvents)
        {
            eventSequence++;
            events.Add(pending with { Sequence = eventSequence });
        }

        pendingEvents.Clear();
        Current = CreateView(state);
        return new GamePublication(Current, events.MoveToImmutable());
    }

    private void AdvanceSimulation(TimeSpan fixedStep)
    {
        AdvanceOperations(fixedStep);
        AdvanceActivity(fixedStep);
        AdvanceBotnet(fixedStep);
    }

    private void Emit(GameEvent gameEvent) => pendingEvents.Add(gameEvent);

    private static GameView CreateView(GameState state)
    {
        var modifiers = state.GetAugmentationModifiers();
        var skillViews = CreateSkillViews(state, modifiers);
        var hacking = skillViews.First(skill => skill.Id == SkillIds.Hacking);
        var player = new PlayerView(
            state.Player.Money,
            state.Player.CurrentServer,
            state.Player.HomeServer,
            state.Player.CurrentDirectory,
            hacking.Level,
            hacking.Experience,
            hacking.LevelStartExperience,
            hacking.ExperienceForNextLevel,
            state.Player.DiscoveredServers.Count,
            skillViews);

        var operations = state.Operations.Active
            .Select(operation => new OperationView(
                operation.Id,
                OperationNames.Get(operation.Type),
                operation.TargetHostname,
                operation.Threads,
                operation.Owner,
                operation.Elapsed,
                operation.Duration,
                operation.Progress))
            .ToImmutableArray();

        var narrativeEntries = state.Chronicle.Entries
            .Select(entry => new NarrativeEntryView(
                entry.Id,
                entry.DefinitionId,
                entry.Text,
                entry.Lifetime,
                entry.Seen))
            .ToImmutableArray();

        var queuedDialogueScenes = state.Chronicle.QueuedDialogueScenes
            .Select(scene =>
            {
                var entry = state.Content.FindDialogueEntry(scene.EntryId);
                var node = entry is null ? null : ChronicleState.FindNode(entry, scene.NodeId);
                if (entry is null || node is null)
                    throw new InvalidOperationException($"Queued dialogue scene '{scene.EntryId}' references missing content.");
                var replies = node.Replies
                    .Select(reply => new DialogueReplyView(reply.Id, reply.Text))
                    .ToImmutableArray();
                return new DialogueSceneView(
                    entry.Id,
                    entry.Title,
                    node.Id,
                    node.Text,
                    replies,
                    replies.IsEmpty);
            })
            .ToImmutableArray();

        var unlocks = new UnlocksView(
            state.Chronicle.EffectiveUnlocks,
            state.Content.Unlocks
                .Select(unlock => new UnlockView(
                    unlock.Id,
                    unlock.Name,
                    unlock.Description,
                    state.Chronicle.IsUnlocked(unlock.Id)))
                .ToImmutableArray());
        var narrative = new NarrativeView(
            narrativeEntries,
            queuedDialogueScenes,
            state.Chronicle.EffectiveCompletedDialogueEntries,
            state.Chronicle.EffectiveDiscoveries);
        var hardware = new HardwareView(
            state.Hardware.EffectiveOwned,
            state.Hardware.GetPresentationUnlocks(state.Content));

        ActivityView? activity = null;
        if (state.Activities.IsActive)
        {
            activity = new ActivityView(
                state.Activities.Kind,
                state.Activities.CourseId,
                state.Activities.FacilityId,
                state.Activities.Mode,
                state.Activities.Elapsed,
                state.Activities.MoneySpent,
                state.Activities.ExperienceGained,
                state.Activities.FactionId,
                state.Activities.WorkKind,
                state.Activities.FactionReputationGained,
                state.Activities.CompanyId,
                state.Activities.RankId,
                state.Activities.CrimeId,
                state.Activities.MoneyEarned,
                state.Activities.CompanyReputationGained);
        }

        return new GameView(
            player,
            new OperationsView(operations),
            unlocks,
            narrative,
            activity,
            hardware,
            CreateBotnetView(state, modifiers));
    }

    private static ImmutableArray<SkillView> CreateSkillViews(GameState state, AugmentationModifiers modifiers)
    {
        var builder = ImmutableArray.CreateBuilder<SkillView>(SkillIds.All.Count);
        foreach (var skillId in SkillIds.All)
        {
            var experience = state.Player.GetExperience(skillId);
            var level = state.GetSkillLevel(skillId, modifiers);
            var levelStart = SkillFormulas.CalculateExperienceForLevel(skillId, level, state.Balance, modifiers);
            var nextLevel = SkillFormulas.CalculateExperienceForLevel(skillId, level + 1, state.Balance, modifiers);
            builder.Add(new SkillView(skillId, level, experience, levelStart, nextLevel));
        }
        return builder.MoveToImmutable();
    }

    private static CommandResult<TResult> UnsafeTypeCast<TResult>(object result) =>
        (CommandResult<TResult>)result;

    private static TResult UnsafeQueryCast<TResult>(object? result) =>
        (TResult)result!;
}
