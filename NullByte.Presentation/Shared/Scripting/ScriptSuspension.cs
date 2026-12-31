using NullByte.Scripting;

namespace NullByte.Presentation.Shared.Scripting;

/// <summary>
/// Narrow presentation abstraction over stopping running scripts before a run reset.
/// </summary>
public interface IScriptSuspender
{
    Task SuspendAsync(CancellationToken cancellationToken = default);
}

public sealed class ScriptRuntimeSuspender : IScriptSuspender
{
    private readonly ScriptRuntime runtime;

    public ScriptRuntimeSuspender(ScriptRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        this.runtime = runtime;
    }

    public Task SuspendAsync(CancellationToken cancellationToken = default) =>
        runtime.SuspendAsync(cancellationToken);
}

public sealed class NullScriptSuspender : IScriptSuspender
{
    public Task SuspendAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
