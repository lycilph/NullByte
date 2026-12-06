using NullByte.Core.Terminal;
using NullByte.Scripting;
using NullByte.Services;

namespace NullByte.Presentation.Tests.Services;

public sealed class ScriptOutputForwarderTests
{
    [Fact]
    public void OutputProduced_AppendsScriptOutputToTerminalSession()
    {
        var scriptHost = new FakeScriptHost();
        var terminalSession = new FakeTerminalSession();

        using var forwarder = new ScriptOutputForwarder(scriptHost, terminalSession);

        scriptHost.Publish("script message");

        var output = Assert.Single(terminalSession.Output);
        Assert.Equal("script message", output.Text);
        Assert.Equal(TerminalOutputKind.Script, output.Kind);
    }

    private sealed class FakeScriptHost : IScriptHost
    {
        public event Action<string>? OutputProduced;

        public Task RunAsync(string source, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public void Publish(string message) => OutputProduced?.Invoke(message);
    }

    private sealed class FakeTerminalSession : ITerminalSession
    {
        private readonly List<TerminalOutputEntry> output = [];

        public string Prompt => "root@nullbyte:~$";
        public IReadOnlyList<TerminalOutputEntry> Output => output;
        public bool IsBusy => false;
        public TerminalOperationProgress? ActiveOperation => null;
        public event Action<TerminalOutputEntry>? OutputAdded;
        public event Action? OutputCleared
        {
            add { }
            remove { }
        }
        public event Action? OperationStateChanged
        {
            add { }
            remove { }
        }

        public void SubmitCommand(string command) { }

        public void AppendOutput(TerminalOutputEntry entry)
        {
            output.Add(entry);
            OutputAdded?.Invoke(entry);
        }
    }
}
