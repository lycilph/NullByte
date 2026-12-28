using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Scripting;
using NullByte.ScriptApi;
using NullByte.Scripting.Adapters;
using NullByte.Scripting.Compilation;

namespace NullByte.Scripting;

public enum ScriptRunStatus
{
    Succeeded,
    CompilationFailed,
    Failed,
    Canceled
}

public sealed record ScriptRunResult(
    ScriptRunStatus Status,
    IReadOnlyList<ScriptDiagnostic> Diagnostics,
    string? Error)
{
    public bool Succeeded => Status == ScriptRunStatus.Succeeded;
}

/// <summary>
/// Compiles and executes player C# scripts off the game loop and off the caller's
/// synchronization context, so a UI thread never compiles or runs script code. Script
/// gameplay calls go only through <see cref="IGame"/> as <c>Actor.Script(scriptId)</c>;
/// stopping a script submits <see cref="CancelOwnedOperationsCommand"/> for that actor.
/// </summary>
public sealed class ScriptHost
{
    private readonly IGame game;
    private readonly OperationWaiter operationWaiter;
    private readonly ScriptCompilationCache compilations = new();

    public ScriptHost(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
        operationWaiter = new OperationWaiter(game);
    }

    public async Task<ScriptRunResult> RunAsync(
        string scriptId,
        string source,
        Action<string> output,
        CancellationToken cancellationToken = default,
        string hostname = "home",
        string filename = "script.cs",
        IReadOnlyList<string>? args = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptId);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(output);

        if (cancellationToken.IsCancellationRequested)
            return CanceledResult();

        // Compilation and script code are CPU-bound and the script's own awaits would otherwise
        // resume on the caller's context (the WPF dispatcher for terminal runs). Start the whole
        // run on the thread pool so neither compilation nor execution ever touches the UI thread.
        return await Task.Run(
            () => RunCoreAsync(scriptId, source, output, hostname, filename, args, cancellationToken),
            CancellationToken.None).ConfigureAwait(false);
    }

    private async Task<ScriptRunResult> RunCoreAsync(
        string scriptId,
        string source,
        Action<string> output,
        string hostname,
        string filename,
        IReadOnlyList<string>? args,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return CanceledResult();

        var compilation = await compilations
            .GetOrCompileAsync(source, filename, readInclude: null, cancellationToken)
            .ConfigureAwait(false);
        if (!compilation.Succeeded)
            return new ScriptRunResult(ScriptRunStatus.CompilationFailed, compilation.Diagnostics, "Script compilation failed.");

        var started = await game.SendAsync(
            new RecordScriptStartedCommand(hostname, filename),
            Actor.System,
            cancellationToken).ConfigureAwait(false);
        if (!started.IsSuccess)
            return new ScriptRunResult(ScriptRunStatus.Failed, [], started.Message ?? "The script could not be started.");

        var actor = Actor.Script(scriptId);
        var api = new ScriptApiAdapter(game, actor, output, cancellationToken, operationWaiter, args);
        try
        {
            await ScriptAssemblyLoader.RunAsync(compilation.Assembly, api, args, cancellationToken).ConfigureAwait(false);
            return new ScriptRunResult(ScriptRunStatus.Succeeded, compilation.Diagnostics, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await CancelOwnedOperationsAsync(actor).ConfigureAwait(false);
            return CanceledResult();
        }
        catch (ScriptApiException exception)
        {
            await CancelOwnedOperationsAsync(actor).ConfigureAwait(false);
            return new ScriptRunResult(ScriptRunStatus.Failed, [], $"{exception.Code}: {exception.Message}");
        }
        catch (Exception exception)
        {
            await CancelOwnedOperationsAsync(actor).ConfigureAwait(false);
            return new ScriptRunResult(ScriptRunStatus.Failed, [], exception.Message);
        }
    }

    private async Task CancelOwnedOperationsAsync(Actor actor)
    {
        await game.SendAsync(new CancelOwnedOperationsCommand(), actor, CancellationToken.None).ConfigureAwait(false);
    }

    private static ScriptRunResult CanceledResult() =>
        new(ScriptRunStatus.Canceled, [], "Script canceled.");
}
