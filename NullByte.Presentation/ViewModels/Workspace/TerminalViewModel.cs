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
        session.OperationStateChanged += OnOperationStateChanged;
    }

    public ObservableCollection<TerminalLineViewModel> OutputLines { get; }

    public string Prompt => session.Prompt;

    public bool IsBusy => session.IsBusy;

    public string OperationDescription => session.ActiveOperation is { } operation
        ? $"{operation.Type.ToUpperInvariant()}  /  {operation.Target}"
        : string.Empty;

    public double OperationProgressPercent =>
        (session.ActiveOperation?.Progress ?? 0) * 100;

    [ObservableProperty]
    public partial string CommandInput { get; set; } = string.Empty;

    [RelayCommand(CanExecute = nameof(CanSubmitCommand))]
    private void SubmitCommand()
    {
        if (string.IsNullOrWhiteSpace(CommandInput) || IsBusy)
            return;

        session.SubmitCommand(CommandInput);
        CommandInput = string.Empty;
    }

    private bool CanSubmitCommand() => !IsBusy;

    [RelayCommand]
    private void CancelOperation()
    {
        if (IsBusy)
            session.SubmitCommand("cancel");
    }

    private void OnOutputAdded(TerminalOutputEntry entry) =>
        OutputLines.Add(ToViewModel(entry));

    private void OnOutputCleared() => OutputLines.Clear();

    private void OnOperationStateChanged()
    {
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(OperationDescription));
        OnPropertyChanged(nameof(OperationProgressPercent));
        SubmitCommandCommand.NotifyCanExecuteChanged();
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
