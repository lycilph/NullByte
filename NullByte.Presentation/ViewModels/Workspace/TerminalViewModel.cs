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
    private readonly List<string> commandHistory = [];
    private readonly HashSet<TerminalOutputEntry> projectedOutputEntries = new(ReferenceEqualityComparer.Instance);
    private CompletionResult? completionResult;
    private string? completionSourceInput;
    private string? lastAppliedCompletionInput;
    private int completionSourceCaret;
    private int lastAppliedCompletionCaret;
    private bool isApplyingCompletion;
    private bool isNavigatingHistory;
    private int historyNavigationIndex = -1;
    private string? historyDraft;
    private int isDisposed;

    public TerminalViewModel(ITerminalSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        this.session = session;
        session.EditorOpenRequested += OnEditorOpenRequested;
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        OutputLines = new ObservableCollection<TerminalLineViewModel>();
        CompletionSuggestions = [];

        var outputAdded = Observable
            .FromEvent<TerminalOutputEntry>(
                handler => session.OutputAdded += handler,
                handler => session.OutputAdded -= handler)
            .Select(entry => (Action)(() => ProjectOutput(entry)));

        var outputCleared = Observable
            .Create<Unit>(observer =>
            {
                Action handler = () => observer.OnNext(Unit.Default);
                session.OutputCleared += handler;
                return Disposable.Create(() => session.OutputCleared -= handler);
            })
            .Select(_ => (Action)(() =>
            {
                OutputLines.Clear();
                projectedOutputEntries.Clear();
            }));

        var promptChanged = Observable
            .Create<Unit>(observer =>
            {
                Action handler = () => observer.OnNext(Unit.Default);
                session.PromptChanged += handler;
                return Disposable.Create(() => session.PromptChanged -= handler);
            })
            .Select(_ => (Action)(() => OnPropertyChanged(nameof(Prompt))));

        var operationStateChanged = Observable
            .Create<Unit>(observer =>
            {
                Action handler = () => observer.OnNext(Unit.Default);
                session.OperationStateChanged += handler;
                return Disposable.Create(() => session.OperationStateChanged -= handler);
            })
            .Select(_ => (Action)RefreshOperationState);

        subscriptions.Add(
            Observable.Merge(outputAdded, outputCleared, operationStateChanged, promptChanged)
                .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
                .Subscribe(
                    update => update(),
                    error => System.Diagnostics.Trace.TraceError(
                        "Terminal view model stream failed: {0}", error)));

        // Subscribe before taking the snapshot so an output appended during construction
        // is either in the snapshot or delivered by the event stream (or both).
        foreach (var entry in session.Output)
            ProjectOutput(entry);
    }

    public ObservableCollection<TerminalLineViewModel> OutputLines { get; }

    public ObservableCollection<TerminalCompletionSuggestionViewModel> CompletionSuggestions { get; }

    public string Prompt => session.Prompt;

    public event Action<string>? EditorOpenRequested;

    /// <summary>Raised when the player types <c>journal</c>; the workspace owns the centre-pane swap.</summary>
    public event Action? JournalOpenRequested;

    public bool IsBusy => session.IsBusy;

    public bool HasCompletionSuggestions => CompletionSuggestions.Count > 0;

    public string OperationHeading => session.ActiveOperation is { } operation
        ? $"{operation.Type.ToUpperInvariant()} IN PROGRESS"
        : string.Empty;

    public string OperationDescription => session.ActiveOperation is { } operation
        ? $"{operation.Type.ToUpperInvariant()}  /  {operation.Target}"
        : string.Empty;

    public double OperationProgressPercent =>
        (session.ActiveOperation?.Progress ?? 0) * 100;

    [ObservableProperty]
    public partial string CommandInput { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int SelectedCompletionIndex { get; set; } = -1;

    /// <summary>
    /// Handles one Tab or Shift+Tab press and returns the caret position after completion.
    /// </summary>
    public async Task<int> CompleteAtAsync(int cursorPosition, bool reverse = false, CancellationToken cancellationToken = default)
    {
        if (IsBusy)
            return cursorPosition;

        cursorPosition = Math.Clamp(cursorPosition, 0, CommandInput.Length);
        var canCycle = completionResult is not null
            && (string.Equals(CommandInput, completionSourceInput, StringComparison.Ordinal)
                && cursorPosition == completionSourceCaret
                || string.Equals(CommandInput, lastAppliedCompletionInput, StringComparison.Ordinal)
                && cursorPosition == lastAppliedCompletionCaret);

        if (!canCycle)
        {
            completionSourceInput = CommandInput;
            completionSourceCaret = cursorPosition;
            try
            {
                completionResult = await session.CompleteAsync(CommandInput, cursorPosition, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return cursorPosition;
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError("Terminal completion failed: {0}", exception);
                ResetCompletionCycle();
                return cursorPosition;
            }
            SelectedCompletionIndex = -1;
            CompletionSuggestions.Clear();

            if (completionResult.Suggestions.Count == 0)
            {
                OnPropertyChanged(nameof(HasCompletionSuggestions));
                ResetCompletionCycle();
                return cursorPosition;
            }

            if (completionResult.Suggestions.Count == 1)
            {
                var caret = ApplyCompletion(completionResult.Suggestions[0].ReplacementText, appendTrailingWhitespace: true);
                DismissCompletions();
                return caret;
            }

            foreach (var suggestion in completionResult.Suggestions)
                CompletionSuggestions.Add(new TerminalCompletionSuggestionViewModel(
                    suggestion.DisplayText,
                    suggestion.Description));

            OnPropertyChanged(nameof(HasCompletionSuggestions));

            SelectedCompletionIndex = reverse
                ? CompletionSuggestions.Count - 1
                : 0;
            return cursorPosition;
        }

        if (CompletionSuggestions.Count == 0)
            return cursorPosition;

        SelectedCompletionIndex = SelectedCompletionIndex < 0
            ? (reverse ? CompletionSuggestions.Count - 1 : 0)
            : (SelectedCompletionIndex + (reverse ? -1 : 1) + CompletionSuggestions.Count)
                % CompletionSuggestions.Count;

        return cursorPosition;
    }

    public void MoveCompletionSelection(int direction)
    {
        if (CompletionSuggestions.Count == 0 || direction == 0)
            return;

        if (SelectedCompletionIndex < 0)
        {
            SelectedCompletionIndex = direction > 0 ? 0 : CompletionSuggestions.Count - 1;
            return;
        }

        SelectedCompletionIndex = Math.Clamp(
            SelectedCompletionIndex + Math.Sign(direction),
            0,
            CompletionSuggestions.Count - 1);
    }

    public void DismissCompletions()
    {
        CompletionSuggestions.Clear();
        OnPropertyChanged(nameof(HasCompletionSuggestions));
        ResetCompletionCycle();
    }

    /// <summary>
    /// Navigates the commands submitted during this application session.
    /// A direction of -1 moves to older commands; +1 moves to newer commands.
    /// </summary>
    public bool NavigateCommandHistory(int direction)
    {
        if (IsBusy || direction == 0 || commandHistory.Count == 0)
            return false;

        if (direction < 0)
        {
            if (historyNavigationIndex < 0)
            {
                historyDraft = CommandInput;
                historyNavigationIndex = commandHistory.Count;
            }

            historyNavigationIndex = Math.Max(0, historyNavigationIndex - 1);
            SetCommandInputFromHistory(commandHistory[historyNavigationIndex]);
            return true;
        }

        if (historyNavigationIndex < 0)
            return false;

        historyNavigationIndex++;
        if (historyNavigationIndex >= commandHistory.Count)
        {
            historyNavigationIndex = -1;
            var draft = historyDraft ?? string.Empty;
            historyDraft = null;
            SetCommandInputFromHistory(draft);
            return true;
        }

        SetCommandInputFromHistory(commandHistory[historyNavigationIndex]);
        return true;
    }

    [RelayCommand(CanExecute = nameof(CanSubmitCommand))]
    private void SubmitCommand()
    {
        if (string.IsNullOrWhiteSpace(CommandInput) || IsBusy)
            return;

        var submittedCommand = CommandInput;
        AddCommandToHistory(submittedCommand);
        DismissCompletions();
        if (string.Equals(submittedCommand.Trim(), "journal", StringComparison.OrdinalIgnoreCase))
        {
            // Presentation-local navigation, like opening a page: echo the command into the
            // transcript (the view is about to be swapped away), then let the workspace show
            // the journal in the centre pane. Nothing is submitted to the game command pipeline.
            session.AppendOutput(new TerminalOutputEntry($"{Prompt}{submittedCommand}", TerminalOutputKind.Command));
            CommandInput = string.Empty;
            JournalOpenRequested?.Invoke();
            return;
        }

        session.SubmitCommand(submittedCommand);
        CommandInput = string.Empty;
    }

    partial void OnCommandInputChanged(string value)
    {
        if (isApplyingCompletion)
            return;

        if (!isNavigatingHistory)
            ResetCommandHistoryNavigation();

        CompletionSuggestions.Clear();
        OnPropertyChanged(nameof(HasCompletionSuggestions));
        ResetCompletionCycle();
    }

    private bool CanSubmitCommand() => !IsBusy;

    private void AddCommandToHistory(string command)
    {
        if (commandHistory.Count == 0
            || !string.Equals(commandHistory[^1], command, StringComparison.Ordinal))
            commandHistory.Add(command);
    }

    private void SetCommandInputFromHistory(string command)
    {
        isNavigatingHistory = true;
        try
        {
            CommandInput = command;
        }
        finally
        {
            isNavigatingHistory = false;
        }
    }

    private void ResetCommandHistoryNavigation()
    {
        historyNavigationIndex = -1;
        historyDraft = null;
    }

    [RelayCommand]
    private void CancelOperation()
    {
        if (IsBusy)
            session.CancelActiveOperation();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0)
            return;

        subscriptions.Dispose();
        session.EditorOpenRequested -= OnEditorOpenRequested;
    }

    public int ApplySelectedCompletion()
    {
        if (completionResult is null || completionResult.Suggestions.Count == 0)
            return completionSourceCaret;

        if (SelectedCompletionIndex < 0)
            SelectedCompletionIndex = 0;

        var replacement = completionResult.Suggestions[SelectedCompletionIndex].ReplacementText;
        return ApplyCompletion(replacement, appendTrailingWhitespace: true);
    }

    private int ApplyCompletion(string replacement, bool appendTrailingWhitespace = false)
    {
        if (completionResult is null || completionSourceInput is null)
            return completionSourceCaret;

        var start = completionResult.ReplacementStart;
        var end = start + completionResult.ReplacementLength;
        var suffix = completionSourceInput[end..];
        var hasFollowingWhitespace = suffix.Length > 0 && char.IsWhiteSpace(suffix[0]);
        var completionSuffix = appendTrailingWhitespace && !hasFollowingWhitespace
            ? " "
            : string.Empty;
        isApplyingCompletion = true;
        try
        {
            CommandInput = completionSourceInput[..start]
                + replacement
                + completionSuffix
                + suffix;
        }
        finally
        {
            isApplyingCompletion = false;
        }

        lastAppliedCompletionInput = CommandInput;
        lastAppliedCompletionCaret = start + replacement.Length + completionSuffix.Length
            + (appendTrailingWhitespace && hasFollowingWhitespace ? 1 : 0);
        return lastAppliedCompletionCaret;
    }

    private static string GetCommonPrefix(IEnumerable<string> values)
    {
        using var enumerator = values.GetEnumerator();
        if (!enumerator.MoveNext())
            return string.Empty;

        var prefix = enumerator.Current;
        while (enumerator.MoveNext())
        {
            var value = enumerator.Current;
            var length = 0;
            while (length < prefix.Length
                && length < value.Length
                && char.ToUpperInvariant(prefix[length]) == char.ToUpperInvariant(value[length]))
                length++;

            prefix = prefix[..length];
            if (prefix.Length == 0)
                break;
        }

        return prefix;
    }

    private void ResetCompletionCycle()
    {
        completionResult = null;
        completionSourceInput = null;
        lastAppliedCompletionInput = null;
        completionSourceCaret = 0;
        lastAppliedCompletionCaret = 0;
        SelectedCompletionIndex = -1;
    }

    private void OnEditorOpenRequested(string path) => EditorOpenRequested?.Invoke(path);

    private void RefreshOperationState()
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;

        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(OperationHeading));
        OnPropertyChanged(nameof(OperationDescription));
        OnPropertyChanged(nameof(OperationProgressPercent));
        SubmitCommandCommand.NotifyCanExecuteChanged();
    }

    private void ProjectOutput(TerminalOutputEntry entry)
    {
        if (!projectedOutputEntries.Add(entry))
            return;

        OutputLines.Add(ToViewModel(entry));
        if (entry.NarrativeDeliveryId is { } deliveryId)
            _ = AcknowledgeNarrativeDeliveryAsync(deliveryId);
    }

    private async Task AcknowledgeNarrativeDeliveryAsync(string deliveryId)
    {
        try
        {
            await session.AcknowledgeNarrativeDeliveryAsync(deliveryId).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError(
                "Could not acknowledge projected narrative delivery '{0}': {1}", deliveryId, exception);
        }
    }

    private static TerminalLineViewModel ToViewModel(TerminalOutputEntry entry) =>
        new(entry.Text, entry.Kind switch
        {
            TerminalOutputKind.System => TerminalLineKind.System,
            TerminalOutputKind.Narrative => TerminalLineKind.Narrative,
            TerminalOutputKind.Command => TerminalLineKind.Command,
            TerminalOutputKind.Script => TerminalLineKind.Script,
            _ => TerminalLineKind.Output
        }, entry.NarrativeDeliveryId);
}

public sealed record TerminalLineViewModel(
    string Text,
    TerminalLineKind Kind = TerminalLineKind.Output,
    string? NarrativeDeliveryId = null);

public sealed record TerminalCompletionSuggestionViewModel(string DisplayText, string? Description);

public enum TerminalLineKind
{
    Output,
    System,
    Narrative,
    Command,
    Script
}
