using System.Windows.Threading;
using NullByte.Core.Terminal;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class TerminalViewModelTests
{
    private sealed class TestDispatcher : ITerminalCommandDispatcher
    {
        public TerminalOperationProgress? ActiveOperation { get; private set; }

        public TerminalCommandCompletionResult CompletionResult { get; set; } =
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

        public TerminalCommandCompletionResult Complete(string input, int cursorPosition) => CompletionResult;

        public TerminalCommandResult Dispatch(string command) =>
            command.Trim().ToLowerInvariant() switch
            {
                "help" => TerminalCommandResult.Continue(
                    new TerminalOutputEntry("Available commands:", TerminalOutputKind.Narrative)),
                "clear" => TerminalCommandResult.Clear(),
                _ => TerminalCommandResult.Continue()
            };
    }

    [Fact]
    public void OperationStarted_ProjectsProgressAndDisablesCommandSubmission()
    {
        var dispatcher = new TestDispatcher();
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher));

        dispatcher.SetOperation(new TerminalOperationProgress("hack", "foodnstuff", 0.4));
        FlushDispatcher();

        Assert.True(viewModel.IsBusy);
        Assert.Equal("HACK  /  foodnstuff", viewModel.OperationDescription);
        Assert.Equal(40, viewModel.OperationProgressPercent);
        Assert.False(viewModel.SubmitCommandCommand.CanExecute(null));
        Assert.True(viewModel.CancelOperationCommand.CanExecute(null));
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
    public void Construct_ApplicationSessionIsNew_ProjectsTranscriptIntoPresentationState()
    {
        var session = new TerminalSession(new TestDispatcher());
        var viewModel = new TerminalViewModel(session);

        Assert.Equal("root@nullbyte:~$", viewModel.Prompt);
        Assert.Collection(
            viewModel.OutputLines,
            line => Assert.Equal(TerminalLineKind.Narrative, line.Kind),
            line => Assert.Equal(TerminalLineKind.System, line.Kind),
            line => Assert.Equal(string.Empty, line.Text),
            line => Assert.Contains("help", line.Text),
            line => Assert.Equal(string.Empty, line.Text),
            line => Assert.Equal(TerminalLineKind.Output, line.Kind));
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
        Assert.Contains(viewModel.OutputLines, line => line.Text == "root@nullbyte:~$ help");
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
    public void CompleteAt_MultipleMatches_CyclesSelectionWithoutApplyingCompletion()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new TerminalCommandCompletionResult(
                5,
                1,
                [
                    new TerminalCommandSuggestion("foodnstuff", "foodnstuff", "Known server"),
                    new TerminalCommandSuggestion("foodnstuff-backup", "foodnstuff-backup", "Known server")
                ])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "hack f"
        };

        var caret = viewModel.CompleteAt(6);

        Assert.Equal("hack f", viewModel.CommandInput);
        Assert.Equal(6, caret);
        Assert.True(viewModel.HasCompletionSuggestions);
        Assert.Equal(0, viewModel.SelectedCompletionIndex);

        caret = viewModel.CompleteAt(caret);
        Assert.Equal("hack f", viewModel.CommandInput);
        Assert.Equal(1, viewModel.SelectedCompletionIndex);
        Assert.Equal(6, caret);

        caret = viewModel.ApplySelectedCompletion();
        Assert.Equal("hack foodnstuff-backup ", viewModel.CommandInput);
        Assert.Equal(23, caret);
    }

    [Fact]
    public void DismissCompletions_MultipleMatches_LeavesCommandInputUnchanged()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new TerminalCommandCompletionResult(
                5,
                1,
                [
                    new TerminalCommandSuggestion("foodnstuff", "foodnstuff"),
                    new TerminalCommandSuggestion("foodnstuff-backup", "foodnstuff-backup")
                ])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "hack f"
        };

        viewModel.CompleteAt(6);
        viewModel.DismissCompletions();

        Assert.Equal("hack f", viewModel.CommandInput);
        Assert.False(viewModel.HasCompletionSuggestions);
        Assert.Empty(viewModel.CompletionSuggestions);
    }

    [Fact]
    public void CompleteAt_SingleMatch_AppliesCompletionWithoutShowingSuggestions()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new TerminalCommandCompletionResult(
                0,
                2,
                [new TerminalCommandSuggestion("help", "help")])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "he"
        };

        var caret = viewModel.CompleteAt(2);

        Assert.Equal("help ", viewModel.CommandInput);
        Assert.Equal(5, caret);
        Assert.False(viewModel.HasCompletionSuggestions);
        Assert.Empty(viewModel.CompletionSuggestions);
        Assert.Equal(-1, viewModel.SelectedCompletionIndex);
    }

    [Fact]
    public void MoveCompletionSelection_NavigatesSuggestionsAndAppliesSelectedCompletion()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new TerminalCommandCompletionResult(
                0,
                2,
                [
                    new TerminalCommandSuggestion("help", "help"),
                    new TerminalCommandSuggestion("hex", "hex")
                ])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "he"
        };

        viewModel.CompleteAt(2);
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
    public void ApplySelectedCompletion_WhenWhitespaceAlreadyFollows_DoesNotDuplicateIt()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new TerminalCommandCompletionResult(
                0,
                2,
                [new TerminalCommandSuggestion("help", "help"), new TerminalCommandSuggestion("hex", "hex")])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "he "
        };

        viewModel.CompleteAt(2);
        var caret = viewModel.ApplySelectedCompletion();

        Assert.Equal("help ", viewModel.CommandInput);
        Assert.Equal(5, caret);
    }

    [Fact]
    public void DismissCompletions_HidesSuggestionList()
    {
        var dispatcher = new TestDispatcher
        {
            CompletionResult = new TerminalCommandCompletionResult(
                0,
                0,
                [new TerminalCommandSuggestion("help", "help")])
        };
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher))
        {
            CommandInput = "he"
        };

        viewModel.CompleteAt(2);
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
