using NullByte.Core.Contracts;

namespace NullByte.Core.Gameplay.Progression;

public sealed class ProgressionRuleService : IDisposable
{
    private readonly IGame game;
    private readonly IReadOnlyList<ProgressionRule> rules;
    private readonly IDisposable subscription;
    private int disposed;

    public ProgressionRuleService(IGame game)
        : this(game, ProgressionRules.All)
    {
    }

    internal ProgressionRuleService(IGame game, IReadOnlyList<ProgressionRule> rules)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(rules);
        this.game = game;
        this.rules = rules;
        subscription = game.Events.Subscribe(OnEvent);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        subscription.Dispose();
    }

    private void OnEvent(GameEvent gameEvent)
    {
        if (Volatile.Read(ref disposed) != 0 || gameEvent is null)
            return;

        foreach (var rule in rules)
        {
            if (!rule.Matches(gameEvent))
                continue;

            try
            {
                _ = game.SendAsync(new ApplyRuleCommand(rule.Id, gameEvent), Actor.System)
                    .ContinueWith(
                        static task => _ = task.Exception,
                        CancellationToken.None,
                        TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                        TaskScheduler.Default);
            }
            catch (Exception)
            {
                // Command failures must not fault the event subscription.
            }
        }
    }
}
