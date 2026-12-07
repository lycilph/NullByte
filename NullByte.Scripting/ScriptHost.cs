using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.ScriptApi;
using NullByte.Scripting.Compilation;
using NullByte.Scripting.Runtime;

namespace NullByte.Scripting;

/// <summary>
/// Coordinates script compilation, actor identity, execution and script-owned cancellation.
/// </summary>
public sealed class ScriptHost : IScriptHost
{
    private readonly IGameSession session;
    private readonly ScriptCompiler compiler = new();
    private readonly ScriptRunner runner = new();

    public ScriptHost(IGame game)
        : this(new GameSession(game))
    {
    }

    public ScriptHost(IGameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        this.session = session;
    }

    public async Task RunAsync(string source, Action<string> output, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(output);
        cancellationToken.ThrowIfCancellationRequested();

        var compilation = await Task.Run(
            () => compiler.Compile(source),
            cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        if (!compilation.Succeeded)
            throw new ScriptCompilationException(compilation.Diagnostics);

        var game = session.Current;
        var actor = new Actor(ActorKind.Script, Guid.NewGuid().ToString("N"));
        var cancellationCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellationRegistration = cancellationToken.Register(
            () => _ = CancelOwnedOperationsAndCompleteAsync(game, actor, cancellationCompletion));

        var api = new ScriptApiAdapter(
            game,
            actor,
            cancellationToken,
            output);

        try
        {
            await runner.RunAsync(compilation, api, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // A script's lifetime bounds the lifetime of its operations: whatever it left running,
            // whether it was never awaited or the script failed, is canceled when the script ends.
            if (cancellationToken.IsCancellationRequested)
                await cancellationCompletion.Task.ConfigureAwait(false);
            else
                await CancelOwnedOperationsAsync(game, actor).ConfigureAwait(false);
        }
    }

    private async Task CancelOwnedOperationsAndCompleteAsync(
        IGame game,
        Actor actor,
        TaskCompletionSource completion)
    {
        try
        {
            await CancelOwnedOperationsAsync(game, actor).ConfigureAwait(false);
            completion.TrySetResult();
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
    }

    private async Task CancelOwnedOperationsAsync(IGame game, Actor actor)
    {
        try
        {
            await game.SubmitAsync(
                new CancelOwnedOperationsCommand(),
                actor,
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // The game is already shutting down; there is no live operation to cancel.
        }
        catch (InvalidOperationException exception)
        {
            System.Diagnostics.Trace.TraceWarning("Could not cancel operations for a stopping script: {0}", exception.Message);
        }
    }

    private sealed class ScriptApiAdapter(
        IGame game,
        Actor actor,
        CancellationToken cancellationToken,
        Action<string> print) : IScriptApi
    {
        public async Task<ScriptHackResult> HackAsync(string hostname)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await game.SubmitAsync(
                new HackCommand(hostname),
                actor,
                cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            return result.Status switch
            {
                CommandResultStatus.Succeeded when result.Value is not null =>
                    new ScriptHackResult(
                        result.Value.Succeeded,
                        result.Value.MoneyTransferred,
                        result.Value.SecurityAfter),
                CommandResultStatus.Rejected when result.Code == CommandResultCodes.OperationCanceled =>
                    throw new OperationCanceledException(cancellationToken),
                CommandResultStatus.Rejected or CommandResultStatus.Failed =>
                    throw new ScriptApiException(
                        result.Code ?? "unknown",
                        result.Message ?? "The hack command could not be completed."),
                _ => throw new InvalidOperationException("The hack command returned an unexpected result.")
            };
        }

        public void Print(string message)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(message);
            print(message);
        }
    }
}
