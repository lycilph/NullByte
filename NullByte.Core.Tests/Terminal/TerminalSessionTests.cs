using NullByte.Core.Terminal;

namespace NullByte.Core.Tests.Terminal;

public sealed class TerminalSessionTests
{
    [Fact]
    public void SubmitCommand_WhileBusy_RejectsCommandsExceptCancel()
    {
        var dispatcher = new RecordingDispatcher();
        var session = new TerminalSession(dispatcher);
        var stateChanges = 0;
        session.OperationStateChanged += () => stateChanges++;
        dispatcher.SetOperation(new TerminalOperationProgress("hack", "foodnstuff", 0.25));

        session.SubmitCommand("status");
        session.SubmitCommand("cancel");

        Assert.True(session.IsBusy);
        Assert.Equal(0.25, session.ActiveOperation!.Progress);
        Assert.Equal(1, stateChanges);
        Assert.Equal("cancel", dispatcher.LastCommand);
    }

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

    [Fact]
    public void EditorRequested_ByDispatcher_ForwardsPathToTerminalConsumers()
    {
        var dispatcher = new RecordingDispatcher();
        var session = new TerminalSession(dispatcher);
        string? requestedPath = null;
        session.EditorRequested += path => requestedPath = path;

        dispatcher.RequestEditor("scripts/tool.cs");

        Assert.Equal("scripts/tool.cs", requestedPath);
    }

    private sealed class RecordingDispatcher : ICommandDispatcher
    {
        public event Action<TerminalOutputEntry>? OutputProduced;
        public event Action? PromptChanged;
        public event Action<string>? EditorRequested;
        public NullByte.Core.GameRuntime.Views.TerminalLocationView? CurrentLocation => null;
        public event Action<TerminalOperationProgress?>? OperationProgressChanged;
        public TerminalOperationProgress? ActiveOperation { get; private set; }

        public Task<CompletionResult> CompleteAsync(string input, int cursorPosition, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CompletionResult(0, 0, []));
        public string? LastCommand { get; private set; }

        public void SetOperation(TerminalOperationProgress? operation)
        {
            ActiveOperation = operation;
            OperationProgressChanged?.Invoke(operation);
        }

        public TerminalResult Dispatch(string command)
        {
            LastCommand = command;
            return TerminalResult.Continue();
        }

        public void Publish(TerminalOutputEntry entry) => OutputProduced?.Invoke(entry);

        public void RequestEditor(string path) => EditorRequested?.Invoke(path);
    }
}
