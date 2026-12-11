using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.Scripting.Compilation;
using NullByte.Scripting.Runtime;

namespace NullByte.Scripting;

/// <summary>
/// Coordinates script compilation, actor identity, execution and script-owned cancellation.
/// This host runs source directly (the showcase/debug path); file-based
/// processes with lifetimes and RAM accounting are managed by
/// <see cref="Runtime.ScriptService"/>.
/// </summary>
public sealed class ScriptHost : IScriptHost
{
    private readonly IGameSession session;
    private readonly IScriptLauncher? launcher;
    private readonly ScriptCompiler compiler = new();
    private readonly ScriptRunner runner = new();

    public ScriptHost(IGame game, IScriptLauncher? launcher = null)
        : this(new GameSession(game), launcher)
    {
    }

    public ScriptHost(IGameSession session, IScriptLauncher? launcher = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        this.session = session;
        this.launcher = launcher;
    }

    public async Task RunAsync(string source, Action<string> output, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(output);
        cancellationToken.ThrowIfCancellationRequested();

        var compilation = await compiler.CompileAsync(source, cancellationToken: cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        if (!compilation.Succeeded)
            throw new ScriptCompilationException(compilation.Diagnostics);

        var game = session.Current;
        var actor = new Actor(ActorKind.Script, Guid.NewGuid().ToString("D"));
        var cancellationCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellationRegistration = cancellationToken.Register(
            () => _ = CancelOwnedOperationsAndCompleteAsync(game, actor, cancellationCompletion));

        var api = new ScriptApiAdapter(
            game,
            game as IGameQueries,
            actor,
            cancellationToken,
            output,
            launcher: launcher);

        try
        {
            await runner.RunAsync(compilation, api, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // A script's lifetime bounds the lifetime of its operations: whatever it left running,
            // whether it was never awaited or the script failed, is canceled when the script ends.
            try
            {
                if (cancellationToken.IsCancellationRequested)
                    await cancellationCompletion.Task.ConfigureAwait(false);
                else
                    await CancelOwnedOperationsAsync(game, actor).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceWarning(
                    "Could not cancel operations for a finished script: {0}", exception.Message);
            }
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
}
