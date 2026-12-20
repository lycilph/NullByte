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

    public ScriptApiAdapter(IGame game, Actor actor, Action<string> output, CancellationToken cancellationToken)
    {
        this.game = game;
        this.actor = actor;
        this.output = output;
        this.cancellationToken = cancellationToken;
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

        // Subscribe before dispatching the command so a fast completion can never be missed.
        var gate = new object();
        var bufferedCompletions = new Dictionary<long, HackCompleted>();
        var bufferedCancellations = new HashSet<long>();
        long? operationId = null;
        var completion = new TaskCompletionSource<HackCompleted>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var subscription = game.Events.Subscribe(gameEvent =>
        {
            lock (gate)
            {
                if (gameEvent is HackCompleted hack)
                {
                    if (operationId is null)
                        bufferedCompletions[hack.OperationId] = hack;
                    else if (hack.OperationId == operationId)
                        completion.TrySetResult(hack);
                }
                else if (gameEvent is OperationCanceled canceled)
                {
                    if (operationId is null)
                        bufferedCancellations.Add(canceled.OperationId);
                    else if (canceled.OperationId == operationId)
                        completion.TrySetCanceled();
                }
            }
        });
        using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));

        var startResult = await game.SendAsync(new HackCommand(threads), actor, cancellationToken).ConfigureAwait(false);
        if (!startResult.IsSuccess)
        {
            throw new ScriptApiException(
                startResult.RejectionCode ?? "hack-rejected",
                startResult.Message ?? "Hack command was rejected.");
        }

        var started = startResult.Value!;
        lock (gate)
        {
            operationId = started.OperationId;
            if (bufferedCompletions.Remove(started.OperationId, out var alreadyCompleted))
                completion.TrySetResult(alreadyCompleted);
            else if (bufferedCancellations.Contains(started.OperationId))
                completion.TrySetCanceled();
        }

        HackCompleted completed;
        try
        {
            completed = await completion.Task.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ScriptApiException("operation-canceled", $"Operation #{started.OperationId} was canceled.");
        }

        return new ScriptHackResult(
            started.OperationId,
            started.TargetHostname,
            started.Duration,
            completed.Succeeded,
            completed.MoneyStolen,
            completed.SecurityAfter,
            completed.ExperienceGained);
    }
}
