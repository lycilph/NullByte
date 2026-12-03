using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels;

/// <summary>
/// Presentation state for the terminal surface. Command execution is intentionally
/// not connected yet; this view establishes the terminal's layout and visual language.
/// </summary>
public partial class MainTerminalViewModel : ObservableObject
{
    public MainTerminalViewModel()
    {
        OutputLines =
        [
            new("NULLBYTE SYSTEMS  /  INTERACTIVE ENVIRONMENT", TerminalLineKind.Narrative),
            new("Terminal session initialized.", TerminalLineKind.System),
            new(""),
            new("Type 'help' to see available commands when the game runtime is connected.", TerminalLineKind.System),
            new(""),
            new("Status", TerminalLineKind.Output)
        ];
    }

    public ObservableCollection<TerminalLineViewModel> OutputLines { get; }

    public string Prompt => "root@nullbyte:~$";
}

public sealed record TerminalLineViewModel(string Text, TerminalLineKind Kind = TerminalLineKind.Output);

public enum TerminalLineKind
{
    Output,
    System,
    Narrative
}
