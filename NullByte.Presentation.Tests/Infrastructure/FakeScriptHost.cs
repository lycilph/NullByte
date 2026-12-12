using NullByte.Scripting;

namespace NullByte.Presentation.Tests.Infrastructure;

/// <summary>Script host stub for view models that only pass it through (e.g. DebugViewModel).</summary>
internal sealed class FakeScriptHost : IScriptHost
{
    public Task RunAsync(string source, Action<string> output, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
