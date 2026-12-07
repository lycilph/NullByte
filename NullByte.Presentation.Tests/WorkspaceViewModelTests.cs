using NullByte.Core.Terminal;
using NullByte.Scripting;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class WorkspaceViewModelTests
{
    [Fact]
    public async Task StopScript_RunningScript_CancelsExecutionAndRestoresCommands()
    {
        var scriptHost = new BlockingScriptHost();
        var dispatcher = new TestDispatcher();
        var terminalSession = new TerminalSession(dispatcher);
        var viewModel = new WorkspaceViewModel(null!, null!, null!, scriptHost, terminalSession);

        var runTask = viewModel.RunShowcaseScriptCommand.ExecuteAsync(null);
        await scriptHost.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(viewModel.IsScriptRunning);
        Assert.False(viewModel.RunShowcaseScriptCommand.CanExecute(null));
        Assert.True(viewModel.StopScriptCommand.CanExecute(null));

        viewModel.StopScriptCommand.Execute(null);
        await runTask;

        Assert.True(scriptHost.CancellationRequested);
        Assert.False(viewModel.IsScriptRunning);
        Assert.True(viewModel.RunShowcaseScriptCommand.CanExecute(null));
        Assert.False(viewModel.StopScriptCommand.CanExecute(null));
        Assert.Equal("Script stopped.", terminalSession.Output[^1].Text);
        Assert.Equal(TerminalOutputKind.Script, terminalSession.Output[^1].Kind);
    }

    private sealed class BlockingScriptHost : IScriptHost
    {
        public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool CancellationRequested { get; private set; }

        public event Action<string>? OutputProduced
        {
            add { }
            remove { }
        }

        public async Task RunAsync(string source, CancellationToken cancellationToken = default)
        {
            Started.TrySetResult(true);
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                CancellationRequested = true;
                throw;
            }
        }
    }

    private sealed class TestDispatcher : ITerminalCommandDispatcher
    {
        public TerminalOperationProgress? ActiveOperation => null;

        public event Action<TerminalOperationProgress?>? OperationProgressChanged
        {
            add { }
            remove { }
        }

        public event Action<TerminalOutputEntry>? OutputProduced
        {
            add { }
            remove { }
        }

        public TerminalCommandResult Dispatch(string command) => TerminalCommandResult.Continue();
    }
}
