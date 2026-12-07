using NullByte.Core.Terminal;
using NullByte.Scripting;

namespace NullByte.Services;

/// <summary>
/// Adapts script output notifications to the application-owned terminal transcript.
/// </summary>
public sealed class ScriptOutputForwarder : IDisposable
{
    private readonly IScriptHost scriptHost;
    private readonly ITerminalSession terminalSession;

    public ScriptOutputForwarder(IScriptHost scriptHost, ITerminalSession terminalSession)
    {
        ArgumentNullException.ThrowIfNull(scriptHost);
        ArgumentNullException.ThrowIfNull(terminalSession);

        this.scriptHost = scriptHost;
        this.terminalSession = terminalSession;
        this.scriptHost.OutputProduced += OnOutputProduced;
    }

    public void Dispose() => scriptHost.OutputProduced -= OnOutputProduced;

    private void OnOutputProduced(string message) =>
        terminalSession.AppendOutput(new TerminalOutputEntry(message, TerminalOutputKind.Script));
}
