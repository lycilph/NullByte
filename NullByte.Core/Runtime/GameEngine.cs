using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Persistence;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

/// <summary>
/// Synchronous executor of mutable game state invoked only on the game-owner thread.
/// The owner thread, mailbox, Rx streams, publication and task completion belong to <see cref="GameRuntime"/>.
/// </summary>
internal sealed class GameEngine
{
    private readonly GameLoopOptions options;
    private readonly GameSetup setup;
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan maxAccumulatedTime;
    private readonly GameCommandDispatcher dispatcher;
    private readonly GameUpdatePipeline updatePipeline;
    private readonly List<GameEvent> pendingEvents = [];
    private GameState state;

    private TimeSpan accumulatedTime;
    private TimeSpan elapsedTime;
    private long eventSequence;

    public GameEngine(GameLoopOptions options, GameSetup setup)
        : this(options, setup, null, false, TimeProvider.System)
    {
    }

    internal GameEngine(GameLoopOptions options, GameSetup setup, TimeProvider timeProvider)
        : this(options, setup, null, false, timeProvider)
    {
    }

    internal GameEngine(GameLoopOptions options, GameSetup setup, GameSnapshot snapshot)
        : this(options, setup, snapshot, true, TimeProvider.System)
    {
    }

    internal GameEngine(
        GameLoopOptions options,
        GameSetup setup,
        GameSnapshot snapshot,
        TimeProvider timeProvider)
        : this(options, setup, snapshot, true, timeProvider)
    {
    }

    private GameEngine(
        GameLoopOptions options,
        GameSetup setup,
        GameSnapshot? snapshot,
        bool restore,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(timeProvider);
        options.Validate();
        setup.Validate();
        this.options = options;
        this.setup = setup;
        this.timeProvider = timeProvider;
        maxAccumulatedTime = TimeSpan.FromTicks(options.FixedStep.Ticks * options.MaxStepsPerIteration);

        var registry = new GameHandlerRegistry();
        GameFeatureRegistration.RegisterAll(registry);
        dispatcher = new GameCommandDispatcher(registry);
        updatePipeline = new GameUpdatePipeline(registry);

        if (restore)
        {
            var restored = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
            state = new GameState(setup, restored, timeProvider);
            elapsedTime = restored.Clock.Elapsed;
        }
        else
        {
            state = RunReset.CreateFresh(setup, timeProvider).State;
        }
        Current = GameProjection.Create(state);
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
        if (actor.Kind != ActorKind.System)
        {
            var requiredUnlock = CapabilityGate.RequiredUnlock(command);
            if (requiredUnlock is not null &&
                state.Mode != GameMode.Freeplay &&
                !state.Chronicle.IsUnlocked(requiredUnlock))
            {
                return CapabilityGate.UnlockRequired<TResult>(requiredUnlock);
            }
        }

        var startIndex = pendingEvents.Count;
        var context = new GameContext(state, setup, Clock, pendingEvents.Add, Prestige);
        var result = dispatcher.ExecuteCommand(command, actor, context);
        if (result.IsSuccess)
        {
            var ruleContext = new GameContext(state, setup, Clock, pendingEvents.Add, Prestige);
            RuleProcessor.Process(ruleContext, pendingEvents, startIndex);
        }

        return result;
    }

    internal TResult ExecuteQuery<TResult>(IQuery<TResult> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var context = new GameContext(state, setup, Clock);
        return dispatcher.ExecuteQuery(query, context);
    }

    /// <summary>Simulation time the last <see cref="Advance"/> discarded at the catch-up limit.</summary>
    internal TimeSpan LastDroppedTime { get; private set; }

    /// <summary>Accumulates real elapsed time and advances due fixed steps.</summary>
    internal int Advance(TimeSpan realElapsed)
    {
        LastDroppedTime = TimeSpan.Zero;
        if (realElapsed <= TimeSpan.Zero || state.IsPaused || state.Speed <= 0)
            return 0;

        var scaled = Math.Min(realElapsed.Ticks * state.Speed, maxAccumulatedTime.Ticks);
        var scaledTicks = (long)Math.Round(scaled, MidpointRounding.AwayFromZero);
        if (scaledTicks <= 0)
            return 0;

        accumulatedTime += TimeSpan.FromTicks(scaledTicks);
        var dropped = TimeSpan.FromTicks((long)Math.Round(realElapsed.Ticks * state.Speed - scaled));
        if (accumulatedTime > maxAccumulatedTime)
        {
            dropped += accumulatedTime - maxAccumulatedTime;
            accumulatedTime = maxAccumulatedTime;
        }

        LastDroppedTime = dropped;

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
        Current = GameProjection.Create(state);
        return new GamePublication(Current, events.MoveToImmutable());
    }

    private void AdvanceSimulation(TimeSpan fixedStep)
    {
        var startIndex = pendingEvents.Count;
        var context = new GameContext(state, setup, Clock, pendingEvents.Add, fixedStep: fixedStep);
        updatePipeline.Execute(context);
        RuleProcessor.Process(context, pendingEvents, startIndex);
    }

    private PrestigeResetResult Prestige()
    {
        var reset = RunReset.Prestige(state, setup, timeProvider);
        state = reset.State;
        return reset;
    }
}
