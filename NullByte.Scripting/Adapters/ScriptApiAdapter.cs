using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Operations;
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
    private readonly IReadOnlyList<string> arguments;
    private readonly IDictionary<string, object?> storage;

    private IScriptPlayerApi? player;
    private IScriptFilesApi? files;
    private IScriptBotnetApi? botnet;
    private IScriptCloudApi? cloud;
    private IScriptActivitiesApi? activities;
    private IScriptFactionsApi? factions;
    private IScriptAugmentationsApi? augmentations;
    private IScriptServerApi? server;
    private IScriptNetworkApi? network;
    private IScriptProcessApi? process;

    public ScriptApiAdapter(
        IGame game,
        Actor actor,
        Action<string> output,
        CancellationToken cancellationToken,
        OperationWaiter operationWaiter,
        IReadOnlyList<string>? args = null,
        IDictionary<string, object?>? storage = null)
    {
        this.game = game;
        this.actor = actor;
        this.output = output;
        this.cancellationToken = cancellationToken;
        this.operationWaiter = operationWaiter;
        arguments = Array.AsReadOnly(args?.ToArray() ?? []);
        this.storage = storage ?? new Dictionary<string, object?>(StringComparer.Ordinal);
    }

    public IReadOnlyList<string> Args => arguments;

    public IScriptPlayerApi Player => player ??= new ScriptPlayerApiAdapter(this);

    public IScriptFilesApi Files => files ??= new UnsupportedScriptFilesApi();

    public IScriptBotnetApi Botnet => botnet ??= new ScriptBotnetApiAdapter(this);

    public IScriptCloudApi Cloud => cloud ??= new UnsupportedScriptCloudApi();

    public IScriptActivitiesApi Activities => activities ??= new UnsupportedScriptActivitiesApi();

    public IScriptFactionsApi Factions => factions ??= new UnsupportedScriptFactionsApi();

    public IScriptAugmentationsApi Augmentations => augmentations ??= new UnsupportedScriptAugmentationsApi();

    public IScriptServerApi Server => server ??= new ScriptServerApiAdapter(this);

    public IScriptNetworkApi Network => network ??= new ScriptNetworkApiAdapter(this);

    public IScriptProcessApi Process => process ??= new UnsupportedScriptProcessApi();

    public IDictionary<string, object?> Storage => storage;

    public void Print(object? value)
    {
        cancellationToken.ThrowIfCancellationRequested();
        output(value?.ToString() ?? string.Empty);
    }

    public async Task SleepAsync(TimeSpan duration)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (duration <= TimeSpan.Zero)
            throw new ScriptApiException("invalid-duration", "Sleep duration must be positive.");

        await RunOperationAsync(
            new SleepCommand(duration),
            static (_, _) => true).ConfigureAwait(false);
    }

    internal IGame Game => game;

    internal Actor Actor => actor;

    internal CancellationToken CancellationToken => cancellationToken;

    internal void RequireCapability(string unlockId)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var view = game.Current;
        if (view.Mode == GameMode.Freeplay ||
            view.Unlocks.Unlocked.Contains(unlockId, StringComparer.Ordinal))
        {
            return;
        }

        throw new ScriptApiException(
            "unlock-required",
            $"This action requires the '{unlockId}' capability, which is not available yet.");
    }

    internal async Task<TResult> RunOperationAsync<TStarted, TResult>(
        ICommand<TStarted> command,
        Func<TStarted, GameEvent, TResult> map)
        where TStarted : IOperationStart
    {
        cancellationToken.ThrowIfCancellationRequested();
        var outcome = await operationWaiter
            .WaitAsync(actor, command, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        return outcome switch
        {
            OperationWaitOutcome<TStarted>.Rejected rejected => throw new ScriptApiException(
                rejected.Code ?? "operation-rejected",
                rejected.Message ?? "Operation command was rejected."),
            OperationWaitOutcome<TStarted>.Canceled canceled => throw new OperationCanceledException(
                canceled.Event.OperationId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                cancellationToken),
            OperationWaitOutcome<TStarted>.Completed completed => map(completed.Started, completed.Event),
            _ => throw new InvalidOperationException("Unexpected operation outcome.")
        };
    }

    internal async Task<TResult> SendCommandAsync<TResult>(ICommand<TResult> command, string failureMessage)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await game.SendAsync(command, actor, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.IsSuccess)
        {
            throw new ScriptApiException(
                result.RejectionCode ?? "command-rejected",
                result.Message ?? failureMessage);
        }

        return result.Value!;
    }
}
