using NullByte.Core.Terminal;
using NullByte.ViewModels.Workspace;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests;

public sealed class TerminalViewModelTests
{
    private sealed class RecordingTerminalSession(IReadOnlyList<TerminalOutputEntry> initialOutput) : ITerminalSession
    {
        public string Prompt => "guest@nullbyte $ ";
        public IReadOnlyList<TerminalOutputEntry> Output
        {
            get
            {
                DuringOutputRead?.Invoke();
                return initialOutput;
            }
        }
        public Action? DuringOutputRead { get; set; }
        public bool IsBusy => false;
        public TerminalOperationProgress? ActiveOperation => null;
        public List<string> AcknowledgedDeliveryIds { get; } = [];

        public event Action<TerminalOutputEntry>? OutputAdded;
        public void RaiseOutput(TerminalOutputEntry entry) => OutputAdded?.Invoke(entry);
        public event Action? PromptChanged { add { } remove { } }
        public event Action<string>? EditorOpenRequested { add { } remove { } }
        public event Action? OutputCleared { add { } remove { } }
        public event Action? OperationStateChanged { add { } remove { } }

        public void SubmitCommand(string command) { }
        public void CancelActiveOperation() { }
        public Task<CompletionResult> CompleteAsync(string input, int cursorPosition, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CompletionResult(0, 0, []));
        public void AppendOutput(TerminalOutputEntry entry) { }
        public Task AcknowledgeNarrativeDeliveryAsync(string deliveryId)
        {
            AcknowledgedDeliveryIds.Add(deliveryId);
            return Task.CompletedTask;
        }
        public void Dispose() { }
    }

    private sealed class TestDispatcher : IRoutineDispatcher
    {
        public TerminalOperationProgress? ActiveOperation { get; private set; }

        public int CancellationRequests { get; private set; }

        public void CancelActiveOperation() => CancellationRequests++;

        public CompletionResult CompletionResult { get; set; } =
            new(0, 0, []);

        public event Action<TerminalOperationProgress?>? OperationProgressChanged;

        public event Action<TerminalOutputEntry>? OutputProduced
        {
            add { }
            remove { }
        }

        public void SetOperation(TerminalOperationProgress? operation)
        {
            ActiveOperation = operation;
            OperationProgressChanged?.Invoke(operation);
        }

        public Task<CompletionResult> CompleteAsync(string input, int cursorPosition, CancellationToken cancellationToken = default) => Task.FromResult(CompletionResult);

        public List<string> DispatchedCommands { get; } = [];

        public TerminalResult Dispatch(string command)
        {
            DispatchedCommands.Add(command);
            return command.Trim().ToLowerInvariant() switch
            {
                "help" => TerminalResult.Continue(
                    new TerminalOutputEntry("Available commands:", TerminalOutputKind.System)),
                "clear" => TerminalResult.Clear(),
                _ => TerminalResult.Continue()
            };
        }
    }

    [Fact]
    public void Construct_WithPendingNarrativeDelivery_ProjectsBeforeAcknowledging()
    {
        var session = new RecordingTerminalSession(
        [
            new TerminalOutputEntry(
                "Incoming transmission",
                TerminalOutputKind.Narrative,
                "delivery-1")
        ]);

        using var viewModel = new TerminalViewModel(session);

        Assert.Equal("Incoming transmission", Assert.Single(viewModel.OutputLines).Text);
        Assert.Equal("delivery-1", Assert.Single(session.AcknowledgedDeliveryIds));
    }

    [Fact]
    public void Construct_OutputArrivesDuringInitialSnapshot_ProjectsItOnlyOnce()
    {
        var entry = new TerminalOutputEntry(
            "Incoming transmission",
            TerminalOutputKind.Narrative,
            "delivery-1");
        var session = new RecordingTerminalSession([entry]);
        session.DuringOutputRead = () => session.RaiseOutput(entry);

        using var viewModel = new TerminalViewModel(session);
        FlushDispatcher();

        Assert.Equal("Incoming transmission", Assert.Single(viewModel.OutputLines).Text);
        Assert.Equal("delivery-1", Assert.Single(session.AcknowledgedDeliveryIds));
    }

    [Fact]
    public void OperationStarted_ProjectsProgressAndDisablesCommandSubmission()
    {
        var dispatcher = new TestDispatcher();
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher));

        dispatcher.SetOperation(new TerminalOperationProgress("hack", "foodnstuff", 0.4));
        FlushDispatcher();

        Assert.True(viewModel.IsBusy);
        Assert.Equal("HACK IN PROGRESS", viewModel.OperationHeading);
        Assert.Equal("HACK  /  foodnstuff", viewModel.OperationDescription);
        Assert.Equal(40, viewModel.OperationProgressPercent);
        Assert.False(viewModel.SubmitCommandCommand.CanExecute(null));
        Assert.True(viewModel.CancelOperationCommand.CanExecute(null));
    }

    [Fact]
    public void CancelOperation_RequestsCancellationWithoutSubmittingTerminalText()
    {
        var dispatcher = new TestDispatcher();
        var session = new TerminalSession(dispatcher);
        var viewModel = new TerminalViewModel(session);
        dispatcher.SetOperation(new TerminalOperationProgress("hack", "foodnstuff", 0.4));

        viewModel.CancelOperationCommand.Execute(null);

        Assert.Equal(1, dispatcher.CancellationRequests);
        Assert.DoesNotContain(session.Output, entry => entry.Text.Contains("cancel", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void OperationStarted_UsesTheActiveOperationTypeInTheHeading()
    {
        var dispatcher = new TestDispatcher();
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher));

        dispatcher.SetOperation(new TerminalOperationProgress("analyze", "foodnstuff", 0.1));
        FlushDispatcher();

        Assert.Equal("ANALYZE IN PROGRESS", viewModel.OperationHeading);
    }

    [Fact]
    public void OperationCompleted_RestoresCommandSubmission()
    {
        var dispatcher = new TestDispatcher();
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher));
        dispatcher.SetOperation(new TerminalOperationProgress("hack", "foodnstuff", 0.4));

        dispatcher.SetOperation(null);
        FlushDispatcher();

        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.SubmitCommandCommand.CanExecute(null));
    }

    [Fact]
    public void SubmitCommand_JournalCommand_RaisesJournalOpenRequestedWithoutDispatching()
    {
        var dispatcher = new TestDispatcher();
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher));
        var raised = false;
        viewModel.JournalOpenRequested += () => raised = true;
        viewModel.CommandInput = "journal";

        viewModel.SubmitCommandCommand.Execute(null);

        Assert.True(raised);
        Assert.Empty(dispatcher.DispatchedCommands);
        Assert.Equal(string.Empty, viewModel.CommandInput);
    }

    [Fact]
    public void Construct_ApplicationSessionIsNew_ProjectsTranscriptIntoPresentationState()
    {
        var session = new TerminalSession(new TestDispatcher());
        var viewModel = new TerminalViewModel(session);

        Assert.Equal("guest@nullbyte $ ", viewModel.Prompt);
        Assert.Collection(
            viewModel.OutputLines,
            line => Assert.Equal(TerminalLineKind.System, line.Kind),
            line => Assert.Equal(TerminalLineKind.System, line.Kind),
            line => Assert.Equal(string.Empty, line.Text),
            line => Assert.Contains("help", line.Text),
            line => Assert.Equal(string.Empty, line.Text));
    }

    [Fact]
    public void AppendOutput_NewSystemMessage_ReflectsItInPresentationState()
    {
        var session = new TerminalSession(new TestDispatcher());
        var viewModel = new TerminalViewModel(session);

        session.AppendOutput(new TerminalOutputEntry("New system message", TerminalOutputKind.System));
        FlushDispatcher();

        Assert.Equal("New system message", viewModel.OutputLines[^1].Text);
        Assert.Equal(TerminalLineKind.System, viewModel.OutputLines[^1].Kind);
    }

    [Fact]
    public void AppendOutput_NarrativeDelivery_ReflectsNarrativePresentationKind()
    {
        var session = new TerminalSession(new TestDispatcher());
        var viewModel = new TerminalViewModel(session);

        session.AppendOutput(new TerminalOutputEntry("Incoming transmission", TerminalOutputKind.Narrative));
        FlushDispatcher();

        Assert.Equal("Incoming transmission", viewModel.OutputLines[^1].Text);
        Assert.Equal(TerminalLineKind.Narrative, viewModel.OutputLines[^1].Kind);
    }

    [Fact]
    public void SubmitCommand_HelpCommand_ClearsInputAndDisplaysHelp()
    {
        var session = new TerminalSession(new TestDispatcher());
        var viewModel = new TerminalViewModel(session)
        {
            CommandInput = "help"
        };

        viewModel.SubmitCommandCommand.Execute(null);
        FlushDispatcher();

        Assert.Equal(string.Empty, viewModel.CommandInput);
        Assert.Contains(viewModel.OutputLines, line => line.Text == "guest@nullbyte $ help");
        Assert.Contains(viewModel.OutputLines, line => line.Text == "Available commands:");
    }

    [Fact]
    public void SubmitCommand_ClearCommand_ReflectsClearedTranscript()
    {
        var session = new TerminalSession(new TestDispatcher());
        var viewModel = new TerminalViewModel(session);

        session.SubmitCommand("clear");
        FlushDispatcher();

        Assert.Empty(viewModel.OutputLines);
    }

    [Fact]
    public void NavigateCommandHistory_SubmittedCommands_NavigatesAndRestoresDraft()
    {
        var viewModel = new TerminalViewModel(new TerminalSession(new TestDispatcher()));

        viewModel.CommandInput = "help";
        viewModel.SubmitCommandCommand.Execute(null);
        viewModel.CommandInput = "clear";
        viewModel.SubmitCommandCommand.Execute(null);
        viewModel.CommandInput = "unfinished draft";

        Assert.True(viewModel.NavigateCommandHistory(-1));
        Assert.Equal("clear", viewModel.CommandInput);
        Assert.True(viewModel.NavigateCommandHistory(-1));
        Assert.Equal("help", viewModel.CommandInput);
        Assert.True(viewModel.NavigateCommandHistory(-1));
        Assert.Equal("help", viewModel.CommandInput);
        Assert.True(viewModel.NavigateCommandHistory(1));
        Assert.Equal("clear", viewModel.CommandInput);
        Assert.True(viewModel.NavigateCommandHistory(1));
        Assert.Equal("unfinished draft", viewModel.CommandInput);
        Assert.False(viewModel.NavigateCommandHistory(1));
    }

    [Fact]
    public void SubmitCommand_ConsecutiveDuplicates_AreStoredOnlyOnceInHistory()
    {
        var viewModel = new TerminalViewModel(new TerminalSession(new TestDispatcher()));

        viewModel.CommandInput = "clear";
        viewModel.SubmitCommandCommand.Execute(null);
        viewModel.CommandInput = "help";
        viewModel.SubmitCommandCommand.Execute(null);
        viewModel.CommandInput = "help";
        viewModel.SubmitCommandCommand.Execute(null);

        Assert.True(viewModel.NavigateCommandHistory(-1));
        Assert.Equal("help", viewModel.CommandInput);
        Assert.True(viewModel.NavigateCommandHistory(-1));
        Assert.Equal("clear", viewModel.CommandInput);
    }

    [Fact]
    public void NavigateCommandHistory_OperationRunning_DoesNotChangeInput()
    {
        var dispatcher = new TestDispatcher();
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher));

        viewModel.CommandInput = "help";
        viewModel.SubmitCommandCommand.Execute(null);
        viewModel.CommandInput = "current input";
        dispatcher.SetOperation(new TerminalOperationProgress("hack", "foodnstuff", 0.4));
        FlushDispatcher();

        Assert.False(viewModel.NavigateCommandHistory(-1));
        Assert.False(viewModel.NavigateCommandHistory(1));
        Assert.Equal("current input", viewModel.CommandInput);
    }

    [Fact]
    public void NavigateCommandHistory_NoSubmittedCommands_ReturnsFalse()
    {
        var viewModel = new TerminalViewModel(new TerminalSession(new TestDispatcher()));

        Assert.False(viewModel.NavigateCommandHistory(-1));
        Assert.Equal(string.Empty, viewModel.CommandInput);
    }

    [Fact]
    public async Task CompleteAt_MultipleMatches_CyclesSelectionWithoutApplyingCompletion()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new CompletionResult(
                5,
                1,
                [
                    new CommandSuggestion("foodnstuff", "foodnstuff", "Known server"),
                    new CommandSuggestion("foodnstuff-backup", "foodnstuff-backup", "Known server")
                ])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "hack f"
        };

        var caret = await viewModel.CompleteAtAsync(6, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("hack f", viewModel.CommandInput);
        Assert.Equal(6, caret);
        Assert.True(viewModel.HasCompletionSuggestions);
        Assert.Equal(0, viewModel.SelectedCompletionIndex);

        caret = await viewModel.CompleteAtAsync(caret, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("hack f", viewModel.CommandInput);
        Assert.Equal(1, viewModel.SelectedCompletionIndex);
        Assert.Equal(6, caret);

        caret = viewModel.ApplySelectedCompletion();
        Assert.Equal("hack foodnstuff-backup ", viewModel.CommandInput);
        Assert.Equal(23, caret);
    }

    [Fact]
    public async Task DismissCompletions_MultipleMatches_LeavesCommandInputUnchanged()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new CompletionResult(
                5,
                1,
                [
                    new CommandSuggestion("foodnstuff", "foodnstuff"),
                    new CommandSuggestion("foodnstuff-backup", "foodnstuff-backup")
                ])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "hack f"
        };

        await viewModel.CompleteAtAsync(6, cancellationToken: TestContext.Current.CancellationToken);
        viewModel.DismissCompletions();

        Assert.Equal("hack f", viewModel.CommandInput);
        Assert.False(viewModel.HasCompletionSuggestions);
        Assert.Empty(viewModel.CompletionSuggestions);
    }

    [Fact]
    public async Task CompleteAt_SingleMatch_AppliesCompletionWithoutShowingSuggestions()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new CompletionResult(
                0,
                2,
                [new CommandSuggestion("help", "help")])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "he"
        };

        var caret = await viewModel.CompleteAtAsync(2, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("help ", viewModel.CommandInput);
        Assert.Equal(5, caret);
        Assert.False(viewModel.HasCompletionSuggestions);
        Assert.Empty(viewModel.CompletionSuggestions);
        Assert.Equal(-1, viewModel.SelectedCompletionIndex);
    }

    [Fact]
    public async Task MoveCompletionSelection_NavigatesSuggestionsAndAppliesSelectedCompletion()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new CompletionResult(
                0,
                2,
                [
                    new CommandSuggestion("help", "help"),
                    new CommandSuggestion("hex", "hex")
                ])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "he"
        };

        await viewModel.CompleteAtAsync(2, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0, viewModel.SelectedCompletionIndex);

        viewModel.MoveCompletionSelection(-1);
        Assert.Equal(0, viewModel.SelectedCompletionIndex);

        viewModel.MoveCompletionSelection(1);
        Assert.Equal(1, viewModel.SelectedCompletionIndex);

        var caret = viewModel.ApplySelectedCompletion();

        Assert.Equal("hex ", viewModel.CommandInput);
        Assert.Equal(4, caret);
    }

    [Fact]
    public async Task ApplySelectedCompletion_WhenWhitespaceAlreadyFollows_DoesNotDuplicateIt()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new CompletionResult(
                0,
                2,
                [new CommandSuggestion("help", "help"), new CommandSuggestion("hex", "hex")])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "he "
        };

        await viewModel.CompleteAtAsync(2, cancellationToken: TestContext.Current.CancellationToken);
        var caret = viewModel.ApplySelectedCompletion();

        Assert.Equal("help ", viewModel.CommandInput);
        Assert.Equal(5, caret);
    }

    [Fact]
    public async Task DismissCompletions_HidesSuggestionList()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new CompletionResult(
                0,
                0,
                [new CommandSuggestion("help", "help")])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "he"
        };

        await viewModel.CompleteAtAsync(2, cancellationToken: TestContext.Current.CancellationToken);
        viewModel.DismissCompletions();

        Assert.False(viewModel.HasCompletionSuggestions);
        Assert.Empty(viewModel.CompletionSuggestions);
    }

    private static void FlushDispatcher()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            DispatcherPriority.ApplicationIdle,
            new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}
