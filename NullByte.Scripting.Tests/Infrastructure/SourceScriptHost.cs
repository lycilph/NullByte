using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.Scripting.Adapters;
using NullByte.Scripting.Compilation;
using NullByte.Scripting.Runtime;

namespace NullByte.Scripting.Tests.Infrastructure;

/// <summary>
/// Test-only source runner (formerly the production showcase `ScriptHost`, removed
/// with the debug-panel showcase script). Executes inline source against the
/// ScriptApi adapter so scripting tests can exercise source-level scripts without
/// the file-based process machinery of `ScriptService`.
/// </summary>
internal sealed class SourceScriptHost(IGameSession session, IScriptLauncher? launcher = null)
{
    private readonly ScriptCompiler compiler = new();
    private readonly ScriptRunner runner = new();

    public SourceScriptHost(IGame game, IScriptLauncher? launcher = null)
        : this(new GameSession(game), launcher)
    {
    }

    public async Task RunAsync(
        string source,
        Action<string> output,
        CancellationToken cancellationToken = default,
        IReadOnlyList<string>? args = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(output);
        cancellationToken.ThrowIfCancellationRequested();

        var compilation = await Task.Run(
            () => compiler.CompileAsync(source, cancellationToken: cancellationToken),
            cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        if (!compilation.Succeeded)
            throw new ScriptCompilationException(compilation.Diagnostics);

        var game = session.Current;
        var actor = new Actor(ActorKind.Script, Guid.NewGuid().ToString("D"));
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var lifetimeToken = lifetime.Token;
        var cancellationCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellationRegistration = lifetimeToken.Register(
            () => _ = CancelOwnedOperationsAndCompleteAsync(game, actor, cancellationCompletion));

        var api = new ScriptApiAdapter(
            game,
            game as IGameQueries,
            actor,
            lifetimeToken,
            output,
            launcher: launcher,
            args: args);

        try
        {
            await runner.RunAsync(compilation, api, lifetimeToken, args).ConfigureAwait(false);
        }
        finally
        {
            lifetime.Cancel();
            await cancellationCompletion.Task.ConfigureAwait(false);
        }
    }

    private static async Task CancelOwnedOperationsAndCompleteAsync(
        IGame game, Actor actor, TaskCompletionSource completion)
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

    private static async Task CancelOwnedOperationsAsync(IGame game, Actor actor)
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
        }
        catch (InvalidOperationException exception)
        {
            System.Diagnostics.Trace.TraceWarning("Could not cancel operations for a stopping script: {0}", exception.Message);
        }
    }
}

/// <summary>
/// Indicates that player-authored source could not be compiled, or was
/// rejected by the scripting safety analysis. Test-infra copy of the former
/// production exception (removed with the showcase host).
/// </summary>
internal sealed class ScriptCompilationException(IReadOnlyList<ScriptDiagnostic> diagnostics)
    : Exception(string.Join(Environment.NewLine, diagnostics.Select(diagnostic => diagnostic.ToString())))
{
    /// <summary>Structured diagnostics with source positions in player-written code.</summary>
    public IReadOnlyList<ScriptDiagnostic> StructuredDiagnostics { get; } = diagnostics;

    /// <summary>Rendered diagnostics, one per line.</summary>
    public IReadOnlyList<string> Diagnostics { get; } =
        diagnostics.Select(diagnostic => diagnostic.ToString()).ToArray();
}
