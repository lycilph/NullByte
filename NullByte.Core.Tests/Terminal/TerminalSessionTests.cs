using NullByte.Core.Terminal;

namespace NullByte.Core.Tests.Terminal;

public sealed class TerminalSessionTests
{
    [Fact]
    public void DispatcherOutputProduced_AfterSubmission_AppendsToTerminalTranscript()
    {
        var dispatcher = new RecordingDispatcher();
        var session = new TerminalSession(dispatcher);
        var added = new List<TerminalOutputEntry>();
        session.OutputAdded += added.Add;

        dispatcher.Publish(new TerminalOutputEntry("Operation completed."));

        Assert.Equal("Operation completed.", session.Output[^1].Text);
        Assert.Equal("Operation completed.", Assert.Single(added).Text);
    }

    private sealed class RecordingDispatcher : ITerminalCommandDispatcher
    {
        public event Action<TerminalOutputEntry>? OutputProduced;
        public event Action<TerminalOperationProgress?>? OperationProgressChanged;
        public TerminalOperationProgress? ActiveOperation { get; private set; }

        public void SetOperation(TerminalOperationProgress? operation)
        {
            ActiveOperation = operation;
            OperationProgressChanged?.Invoke(operation);
        }

        public TerminalCommandResult Dispatch(string command) =>
            TerminalCommandResult.Continue();

        public void Publish(TerminalOutputEntry entry) => OutputProduced?.Invoke(entry);
    }
}
