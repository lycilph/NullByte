using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Progression;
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

    public GameEngine(GameLoopOptions options)
        : this(options, GameSetup.Starter)
    {
    }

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
            state = new GameState(setup);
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
            StartStudyCommand startStudy => UnsafeTypeCast<TResult>(Handle(startStudy, actor)),
            StopActivityCommand stopActivity => UnsafeTypeCast<TResult>(Handle(stopActivity, actor)),
            SetActivityModeCommand setActivityMode => UnsafeTypeCast<TResult>(Handle(setActivityMode, actor)),
            JoinFactionCommand joinFaction => UnsafeTypeCast<TResult>(Handle(joinFaction, actor)),
            StartFactionWorkCommand startFactionWork => UnsafeTypeCast<TResult>(Handle(startFactionWork, actor)),
            PurchaseAugmentationCommand purchaseAugmentation => UnsafeTypeCast<TResult>(Handle(purchaseAugmentation, actor)),
            InstallAugmentationsCommand installAugmentations => UnsafeTypeCast<TResult>(Handle(installAugmentations, actor)),
            PurchaseHardwareCommand purchaseHardware => UnsafeTypeCast<TResult>(Handle(purchaseHardware, actor)),
            _ => CommandResult<TResult>.Failed($"No handler is registered for command '{command.GetType().Name}'.")
        };
    }

    internal TResult ExecuteQuery<TResult>(IQuery<TResult> query)
    {
        ArgumentNullException.ThrowIfNull(query);

        return query switch
        {
            GetMoneyQuery getMoney => UnsafeQueryCast<TResult>(Handle(getMoney)),
            GetPlayerProfileQuery playerProfile => UnsafeQueryCast<TResult>(Handle(playerProfile)),
            GetNetworkOverviewQuery networkOverview => UnsafeQueryCast<TResult>(Handle(networkOverview)),
            GetServerDetailsQuery serverDetails => UnsafeQueryCast<TResult>(Handle(serverDetails)),
            GetDirectoryListingQuery directoryListing => UnsafeQueryCast<TResult>(Handle(directoryListing)),
            GetFileContentQuery fileContent => UnsafeQueryCast<TResult>(Handle(fileContent)),
            GetStudyCatalogQuery studyCatalog => UnsafeQueryCast<TResult>(Handle(studyCatalog)),
            GetFactionsQuery factions => UnsafeQueryCast<TResult>(Handle(factions)),
            GetAugmentationCatalogQuery augmentationCatalog => UnsafeQueryCast<TResult>(Handle(augmentationCatalog)),
            GetHardwareCatalogQuery hardwareCatalog => UnsafeQueryCast<TResult>(Handle(hardwareCatalog)),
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
    }

    private void Emit(GameEvent gameEvent) => pendingEvents.Add(gameEvent);

    private static GameView CreateView(GameState state)
    {
        var hackingLevel = state.GetHackingLevel();
        var skillMultiplier = state.GetAugmentationModifiers().Get(AugmentationModifier.HackingSkill);
        var hackingLevelStart = HackingFormulas.CalculateExperienceForLevel(hackingLevel, state.Balance, skillMultiplier);
        var hackingNextLevel = HackingFormulas.CalculateExperienceForLevel(hackingLevel + 1, state.Balance, skillMultiplier);
        var player = new PlayerView(
            state.Player.Money,
            state.Player.CurrentServer,
            state.Player.HomeServer,
            state.Player.CurrentDirectory,
            hackingLevel,
            state.Player.HackingExperience,
            hackingLevelStart,
            hackingNextLevel,
            state.Player.DiscoveredServers.Count);

        var operations = state.Operations.Active
            .Select(operation => new OperationView(
                operation.Id,
                OperationName(operation.Type),
                operation.TargetHostname,
                operation.Threads,
                operation.Owner,
                operation.Elapsed,
                operation.Duration,
                operation.Progress))
            .ToImmutableArray();

        var narrativeEntries = state.Progression.Entries
            .Select(entry => new NarrativeEntryView(
                entry.Id,
                entry.DefinitionId,
                entry.Text,
                entry.Scope,
                entry.Seen))
            .ToImmutableArray();

        var progression = new ProgressionView(state.Progression.EffectiveUnlocks);
        var hardware = new HardwareView(
            state.Hardware.EffectiveOwned,
            HardwareRules.GetPresentationUnlocks(state.Content, state.Hardware));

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
                state.Activities.HackingExperienceGained,
                state.Activities.FactionId,
                state.Activities.WorkKind,
                state.Activities.FactionReputationGained);
        }

        return new GameView(
            player,
            new OperationsView(operations),
            progression,
            new NarrativeView(narrativeEntries),
            activity,
            hardware);
    }

    private static string OperationName(OperationType type) => type switch
    {
        OperationType.Hack => "hack",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown operation type.")
    };

    private static CommandResult<TResult> UnsafeTypeCast<TResult>(object result) =>
        (CommandResult<TResult>)result;

    private static TResult UnsafeQueryCast<TResult>(object? result) =>
        (TResult)result!;
}
