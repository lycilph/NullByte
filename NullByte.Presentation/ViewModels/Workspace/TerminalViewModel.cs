using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Terminal;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation projection of the application-owned terminal session.
/// </summary>
public partial class TerminalViewModel : ObservableObject, IDisposable
{
    private readonly ITerminalSession session;
    private readonly CompositeDisposable subscriptions = new();
    private readonly Dispatcher dispatcher;
    private int isDisposed;

    public TerminalViewModel(ITerminalSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        this.session = session;
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        OutputLines = new ObservableCollection<TerminalLineViewModel>(
            session.Output.Select(ToViewModel));

        var outputAdded = Observable
            .FromEvent<TerminalOutputEntry>(
                handler => session.OutputAdded += handler,
                handler => session.OutputAdded -= handler)
            .Select(entry => (Action)(() => OutputLines.Add(ToViewModel(entry))));

        var outputCleared = Observable
            .Create<Unit>(observer =>
            {
                Action handler = () => observer.OnNext(Unit.Default);
                session.OutputCleared += handler;
                return Disposable.Create(() => session.OutputCleared -= handler);
            })
            .Select(_ => (Action)OutputLines.Clear);

        var operationStateChanged = Observable
            .Create<Unit>(observer =>
            {
                Action handler = () => observer.OnNext(Unit.Default);
                session.OperationStateChanged += handler;
                return Disposable.Create(() => session.OperationStateChanged -= handler);
            })
            .Select(_ => (Action)RefreshOperationState);

        subscriptions.Add(
            Observable.Merge(outputAdded, outputCleared, operationStateChanged)
                .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
                .Subscribe(
                    update => update(),
                    error => System.Diagnostics.Trace.TraceError(
                        "Terminal view model stream failed: {0}", error)));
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

    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0)
            return;

        subscriptions.Dispose();
    }

    private void RefreshOperationState()
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;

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
            TerminalOutputKind.Script => TerminalLineKind.Script,
            _ => TerminalLineKind.Output
        });
}

public sealed record TerminalLineViewModel(string Text, TerminalLineKind Kind = TerminalLineKind.Output);

public enum TerminalLineKind
{
    Output,
    System,
    Narrative,
    Command,
    Script
}
