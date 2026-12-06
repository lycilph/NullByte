using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Terminal;
using System.Collections.ObjectModel;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation projection of the application-owned terminal session.
/// </summary>
public partial class TerminalViewModel : ObservableObject
{
    private readonly ITerminalSession session;

    public TerminalViewModel(ITerminalSession session)
    {
        this.session = session;

        OutputLines = new ObservableCollection<TerminalLineViewModel>(
            session.Output.Select(ToViewModel));

        session.OutputAdded += OnOutputAdded;
        session.OutputCleared += OnOutputCleared;
    }

    public ObservableCollection<TerminalLineViewModel> OutputLines { get; }

    public string Prompt => session.Prompt;

    [ObservableProperty]
    public partial string CommandInput { get; set; } = string.Empty;

    [RelayCommand]
    private void SubmitCommand()
    {
        if (string.IsNullOrWhiteSpace(CommandInput))
        {
            return;
        }

        session.SubmitCommand(CommandInput);
        CommandInput = string.Empty;
    }

    [RelayCommand]
    private void CancelOperation()
    {
        session.SubmitCommand("cancel");
    }

    private void OnOutputAdded(TerminalOutputEntry entry)
    {
        OutputLines.Add(ToViewModel(entry));
    }

    private void OnOutputCleared()
    {
        OutputLines.Clear();
    }

    private static TerminalLineViewModel ToViewModel(TerminalOutputEntry entry) =>
        new(entry.Text, entry.Kind switch
        {
            TerminalOutputKind.System => TerminalLineKind.System,
            TerminalOutputKind.Narrative => TerminalLineKind.Narrative,
            TerminalOutputKind.Command => TerminalLineKind.Command,
            _ => TerminalLineKind.Output
        });
}

public sealed record TerminalLineViewModel(string Text, TerminalLineKind Kind = TerminalLineKind.Output);

public enum TerminalLineKind
{
    Output,
    System,
    Narrative,
    Command
}
