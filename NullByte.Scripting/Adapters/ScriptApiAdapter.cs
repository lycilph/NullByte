using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

/// <summary>
/// Maps the script-facing API onto Core commands and queries using the script's actor.
/// </summary>
internal sealed class ScriptApiAdapter : IScriptApi
{
    private readonly IGame game;
    private readonly Actor actor;
    private readonly Action<string> output;
    private readonly CancellationToken cancellationToken;
    private readonly OperationWaiter operationWaiter;

    public ScriptApiAdapter(
        IGame game,
        Actor actor,
        Action<string> output,
        CancellationToken cancellationToken,
        OperationWaiter operationWaiter)
    {
        this.game = game;
        this.actor = actor;
        this.output = output;
        this.cancellationToken = cancellationToken;
        this.operationWaiter = operationWaiter;
        Botnet = new ScriptBotnetApiAdapter(game, actor, cancellationToken);
    }

    public IScriptBotnetApi Botnet { get; }

    public void Print(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();
        output(message);
    }

    public async Task<ScriptPlayerProfile> GetPlayerAsync()
    {
        EnsureCapabilityAvailable(UnlockIds.PlayerProfile);
        var profile = await game.QueryAsync(new GetPlayerProfileQuery(), cancellationToken).ConfigureAwait(false);
        return new ScriptPlayerProfile(
            profile.Money,
            profile.HomeServer,
            profile.CurrentServer,
            profile.CurrentDirectory,
            profile.HackingLevel,
            profile.HackingExperience,
            profile.DiscoveredServers.ToArray());
    }

    public Task<ScriptHackResult> HackAsync(int threads = 1) =>
        RunOperationAsync(
            new HackCommand(threads),
            static (started, gameEvent) =>
            {
                var hack = (HackCompleted)gameEvent;
                return new ScriptHackResult(
                    started.OperationId,
                    started.TargetHostname,
                    started.Duration,
                    hack.Succeeded,
                    hack.MoneyStolen,
                    hack.SecurityAfter,
                    hack.ExperienceGained);
            });

    public Task<ScriptGrowResult> GrowAsync(int threads = 1) =>
        RunOperationAsync(
            new GrowCommand(threads),
            static (started, gameEvent) =>
            {
                var grow = (GrowCompleted)gameEvent;
                return new ScriptGrowResult(
                    started.OperationId,
                    started.TargetHostname,
                    started.Duration,
                    grow.MoneyGrown,
                    grow.SecurityAfter,
                    grow.ExperienceGained);
            });

    public Task<ScriptWeakenResult> WeakenAsync(int threads = 1) =>
        RunOperationAsync(
            new WeakenCommand(threads),
            static (started, gameEvent) =>
            {
                var weaken = (WeakenCompleted)gameEvent;
                return new ScriptWeakenResult(
                    started.OperationId,
                    started.TargetHostname,
                    started.Duration,
                    weaken.SecurityReduced,
                    weaken.SecurityAfter,
                    weaken.ExperienceGained);
            });

    public Task<ScriptBackdoorResult> BackdoorAsync() =>
        RunOperationAsync(
            new BackdoorCommand(),
            static (started, _) => new ScriptBackdoorResult(
                started.OperationId,
                started.TargetHostname,
                started.Duration));

    private void EnsureCapabilityAvailable(string unlockId)
    {
        var view = game.Current;
        if (view.Mode == ProgressionMode.Freeplay || view.Unlocks.Unlocked.Contains(unlockId, StringComparer.Ordinal))
            return;

        throw new ScriptApiException(
            "unlock-required",
            $"This action requires the '{unlockId}' capability, which is not available yet.");
    }

    private async Task<TResult> RunOperationAsync<TStarted, TResult>(
        ICommand<TStarted> command,
        Func<TStarted, GameEvent, TResult> map)
        where TStarted : IOperationStart
    {
        cancellationToken.ThrowIfCancellationRequested();

        var outcome = await operationWaiter
            .WaitAsync(actor, command, cancellationToken)
            .ConfigureAwait(false);
        switch (outcome)
        {
            case OperationWaitOutcome<TStarted>.Rejected rejected:
                throw new ScriptApiException(
                    rejected.Code ?? "operation-rejected",
                    rejected.Message ?? "Operation command was rejected.");
            case OperationWaitOutcome<TStarted>.Canceled canceled:
                cancellationToken.ThrowIfCancellationRequested();
                throw new ScriptApiException(
                    "operation-canceled",
                    $"Operation #{canceled.Started.OperationId} was canceled.");
            case OperationWaitOutcome<TStarted>.Completed completed:
                return map(completed.Started, completed.Event);
            default:
                throw new InvalidOperationException("Unexpected operation outcome.");
        }
    }
}
