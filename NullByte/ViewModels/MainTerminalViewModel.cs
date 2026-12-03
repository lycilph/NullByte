using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Application.Terminal;

namespace NullByte.ViewModels;

/// <summary>
/// Presentation projection of the application-owned terminal session.
/// </summary>
public partial class MainTerminalViewModel : ObservableObject
{
    private readonly ITerminalSession session;

    public MainTerminalViewModel(ITerminalSession session)
    {
        this.session = session;

        OutputLines = new ObservableCollection<TerminalLineViewModel>(
            session.Output.Select(ToViewModel));

        session.OutputAdded += OnOutputAdded;
    }

    public ObservableCollection<TerminalLineViewModel> OutputLines { get; }

    public string Prompt => session.Prompt;

    private void OnOutputAdded(TerminalOutputEntry entry)
    {
        OutputLines.Add(ToViewModel(entry));
    }

    private static TerminalLineViewModel ToViewModel(TerminalOutputEntry entry) =>
        new(entry.Text, entry.Kind switch
        {
            TerminalOutputKind.System => TerminalLineKind.System,
            TerminalOutputKind.Narrative => TerminalLineKind.Narrative,
            _ => TerminalLineKind.Output
        });
}

public sealed record TerminalLineViewModel(string Text, TerminalLineKind Kind = TerminalLineKind.Output);

public enum TerminalLineKind
{
    Output,
    System,
    Narrative
}
