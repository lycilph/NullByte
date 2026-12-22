using NullByte.Core.Contracts;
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
    private readonly HackOperationWaiter hackWaiter;

    public ScriptApiAdapter(
        IGame game,
        Actor actor,
        Action<string> output,
        CancellationToken cancellationToken,
        HackOperationWaiter hackWaiter)
    {
        this.game = game;
        this.actor = actor;
        this.output = output;
        this.cancellationToken = cancellationToken;
        this.hackWaiter = hackWaiter;
    }

    public void Print(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();
        output(message);
    }

    public async Task<ScriptPlayerProfile> GetPlayerAsync()
    {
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

    public async Task<ScriptHackResult> HackAsync(int threads = 1)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var outcome = await hackWaiter
            .WaitAsync(actor, new HackCommand(threads), cancellationToken)
            .ConfigureAwait(false);
        switch (outcome)
        {
            case HackOperationOutcome.Rejected rejected:
                throw new ScriptApiException(
                    rejected.Code ?? "hack-rejected",
                    rejected.Message ?? "Hack command was rejected.");
            case HackOperationOutcome.Canceled canceled:
                cancellationToken.ThrowIfCancellationRequested();
                throw new ScriptApiException(
                    "operation-canceled",
                    $"Operation #{canceled.Started.OperationId} was canceled.");
            case HackOperationOutcome.Completed completed:
                var started = completed.Started;
                var hack = completed.Event;
                return new ScriptHackResult(
                    started.OperationId,
                    started.TargetHostname,
                    started.Duration,
                    hack.Succeeded,
                    hack.MoneyStolen,
                    hack.SecurityAfter,
                    hack.ExperienceGained);
            default:
                throw new InvalidOperationException("Unexpected hack operation outcome.");
        }
    }
}
