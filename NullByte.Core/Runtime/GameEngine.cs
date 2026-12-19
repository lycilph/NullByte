using System.Collections.Immutable;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Views;

namespace NullByte.Core.Runtime;

/// <summary>
/// Synchronous owner of mutable game state. All methods run on the game-owner thread
/// (in tests they may be driven directly with a manual clock).
/// </summary>
internal sealed partial class GameEngine
{
    private readonly GameLoopOptions options;
    private readonly TimeSpan maxAccumulatedTime;
    private readonly List<GameEvent> pendingEvents = [];
    private readonly GameState state = new();

    private TimeSpan accumulatedTime;
    private TimeSpan elapsedTime;
    private long eventSequence;
    private const double speed = 1d;

    public GameEngine(GameLoopOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        this.options = options;
        maxAccumulatedTime = TimeSpan.FromTicks(options.FixedStep.Ticks * options.MaxStepsPerIteration);
        Current = CreateView();
    }

    public GameView Current { get; private set; }

    public GameClock Clock => new(elapsedTime, speed, false);

    internal TimeSpan? TimeUntilNextStep
    {
        get
        {
            var remainingTicks = options.FixedStep.Ticks - accumulatedTime.Ticks;
            if (remainingTicks <= 0)
                return TimeSpan.Zero;

            return TimeSpan.FromTicks((long)Math.Ceiling(remainingTicks / speed));
        }
    }

    internal CommandResult<TResult> ExecuteCommand<TResult>(ICommand<TResult> command, Actor actor)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command is EarnMoneyCommand earnMoney)
            return UnsafeTypeCast<TResult>(Handle(earnMoney, actor));

        return CommandResult<TResult>.Failed($"No handler is registered for command '{command.GetType().Name}'.");
    }

    internal TResult ExecuteQuery<TResult>(IQuery<TResult> query)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query is GetMoneyQuery getMoney)
            return (TResult)(object)Handle(getMoney);

        throw new NotSupportedException($"No handler is registered for query '{query.GetType().Name}'.");
    }

    /// <summary>Accumulates real elapsed time and advances due fixed steps.</summary>
    internal int Advance(TimeSpan realElapsed)
    {
        if (realElapsed <= TimeSpan.Zero || speed <= 0d)
            return 0;

        var scaledTicks = (long)Math.Round(realElapsed.Ticks * speed, MidpointRounding.AwayFromZero);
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
        Current = CreateView();
        return new GamePublication(Current, events.MoveToImmutable());
    }

    private void AdvanceSimulation(TimeSpan fixedStep)
    {
        // Simulation and timed operations advance here in later rewrite stages.
    }

    private void Emit(GameEvent gameEvent) => pendingEvents.Add(gameEvent);

    private static GameView CreateView(GameState state) => new(new PlayerView(state.Player.Money));

    private GameView CreateView() => CreateView(state);

    private static CommandResult<TResult> UnsafeTypeCast<TResult>(object result) =>
        (CommandResult<TResult>)result;
}
