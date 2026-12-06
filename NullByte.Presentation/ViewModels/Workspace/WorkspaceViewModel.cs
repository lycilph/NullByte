using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Terminal;
using NullByte.Scripting;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject
{
    private readonly IScriptHost scriptHost;
    private readonly ITerminalSession terminalSession;

    [ObservableProperty]
    public partial WorkspaceMenuViewModel Menu { get; set; }

    [ObservableProperty]
    public partial StatsViewModel Stats { get; set; }

    [ObservableProperty]
    public partial TerminalViewModel Terminal { get; set; }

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

    [RelayCommand]
    private async Task RunShowcaseScriptAsync()
    {
        const string source = """
            var result = await ns.HackAsync("foodnstuff");
            ns.Print($"Hack completed: {(result.Succeeded ? "success" : "failed")}; ${result.MoneyTransferred:N2} transferred.");
            """;

        try
        {
            await scriptHost.RunAsync(source);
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
    }
}
