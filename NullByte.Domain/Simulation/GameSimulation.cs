using NullByte.Domain.Facts;
using NullByte.Domain.Gameplay;

namespace NullByte.Domain.Simulation;

/// <summary>Coordinates domain simulation for one fixed-duration step.</summary>
public sealed class GameSimulation : IGameSimulation
{
    private readonly BotnetFormulas botnetFormulas;

    public GameSimulation() : this(new BotnetFormulas(new BalanceConfig())) { }

    public GameSimulation(BotnetFormulas botnetFormulas)
    {
        this.botnetFormulas = botnetFormulas ?? throw new ArgumentNullException(nameof(botnetFormulas));
    }

    public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (elapsedTime <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsedTime), "Simulation duration must be positive.");

        // Botnet is deliberately self-contained: it emits no progression facts or narrative events.
        if (state.Botnet.NodeCount == 0)
            return Array.Empty<IGameFact>();

        var earned = botnetFormulas.CalculateTotalProduction(state.Botnet) * elapsedTime.TotalSeconds;
        if (!double.IsFinite(earned) || earned < 0)
            throw new InvalidOperationException("Botnet production produced an invalid earnings amount.");

        if (earned > 0)
        {
            var remainingMoneyCapacity = decimal.MaxValue - state.Player.Money;
            decimal playerEarnings;
            try
            {
                playerEarnings = checked((decimal)earned);
            }
            catch (OverflowException)
            {
                playerEarnings = remainingMoneyCapacity;
            }

            if (playerEarnings > remainingMoneyCapacity)
                playerEarnings = remainingMoneyCapacity;

            // Validate and record lifetime earnings first. Player earnings are capped above,
            // so the following decimal addition cannot overflow after the botnet has changed.
            state.Botnet.RecordEarnings(earned);
            state.Player.AddMoney(playerEarnings);
        }

        // Passive income is a direct state update, not a progression or narrative trigger.
        return Array.Empty<IGameFact>();
    }
}
