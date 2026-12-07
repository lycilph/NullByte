using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Terminal;
using NullByte.Scripting;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject
{
    private readonly IScriptHost scriptHost;
    private readonly ITerminalSession terminalSession;
    private CancellationTokenSource? scriptCancellation;

    [ObservableProperty]
    public partial WorkspaceMenuViewModel Menu { get; set; }

    [ObservableProperty]
    public partial StatsViewModel Stats { get; set; }

    [ObservableProperty]
    public partial TerminalViewModel Terminal { get; set; }

    [ObservableProperty]
    public partial bool IsScriptRunning { get; set; }

    public WorkspaceViewModel(
        WorkspaceMenuViewModel menu,
        TerminalViewModel terminal,
        StatsViewModel stats,
        IScriptHost scriptHost,
        ITerminalSession terminalSession)
    {
        ArgumentNullException.ThrowIfNull(scriptHost);
        ArgumentNullException.ThrowIfNull(terminalSession);

        Menu = menu;
        Terminal = terminal;
        Stats = stats;
        this.scriptHost = scriptHost;
        this.terminalSession = terminalSession;
    }

    partial void OnIsScriptRunningChanged(bool value)
    {
        RunShowcaseScriptCommand.NotifyCanExecuteChanged();
        StopScriptCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanRunShowcaseScript))]
    private async Task RunShowcaseScriptAsync()
    {
        const string source = """
            var result = await nb.HackAsync("foodnstuff");
            nb.Print($"Hack completed: {(result.Succeeded ? "success" : "failed")}; ${result.MoneyTransferred:N2} transferred.");
            """;

        using var cancellation = new CancellationTokenSource();
        scriptCancellation = cancellation;
        IsScriptRunning = true;

        try
        {
            await scriptHost.RunAsync(source, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            terminalSession.AppendOutput(new TerminalOutputEntry("Script stopped.", TerminalOutputKind.Script));
        }
        catch (ScriptCompilationException exception)
        {
            foreach (var diagnostic in exception.Diagnostics)
                terminalSession.AppendOutput(new TerminalOutputEntry(diagnostic, TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            terminalSession.AppendOutput(
                new TerminalOutputEntry($"Script failed: {exception.Message}", TerminalOutputKind.System));
        }
        finally
        {
            scriptCancellation = null;
            IsScriptRunning = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsScriptRunning))]
    private void StopScript() => scriptCancellation?.Cancel();

    private bool CanRunShowcaseScript() => !IsScriptRunning;
}
