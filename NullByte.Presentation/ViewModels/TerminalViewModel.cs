using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Projection;
using NullByte.Presentation.Terminal;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.ViewModels;

public sealed partial class TerminalViewModel : ObservableObject, IDisposable
{
    private readonly ITerminal terminal;
    private readonly IDispatcher dispatcher;
    private readonly INewGameService? newGames;
    private readonly TerminalCommandCatalog catalog;
    private readonly TerminalCompletionContext completionContext;
    private readonly IDisposable subscription;
    private readonly ViewProjection projection;
    private CancellationTokenSource? completionCancellation;
    private long completionVersion;
    private bool disposed;

    [ObservableProperty]
    public partial string Input { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Prompt { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInputEnabled))]
    public partial bool IsSubmitting { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInputEnabled))]
    public partial bool IsBlocked { get; set; }

    [ObservableProperty]
    public partial bool IsCompletionOpen { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> CompletionCandidates { get; set; } = [];

    [ObservableProperty]
    public partial string? HighlightedCandidate { get; set; }

    public bool IsInputEnabled => !IsSubmitting && !IsBlocked;

    public TerminalViewModel(
        IGame game,
        ITerminal terminal,
        IDispatcher dispatcher,
        TerminalCommandCatalog catalog,
        TerminalCompletionContext completionContext,
        INewGameService? newGames = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(completionContext);

        this.terminal = terminal;
        this.dispatcher = dispatcher;
        this.newGames = newGames;
        this.catalog = catalog;
        this.completionContext = completionContext;

        Lines.Add(new TerminalEntry("NullByte terminal ready. Type 'help' for commands.", TerminalEntryKind.System));
        subscription = terminal.Notifications.Subscribe(entry => dispatcher.Post(() => Lines.Add(entry)));
        terminal.ClearRequested += OnClearRequested;
        if (newGames is not null)
            newGames.GameStarted += OnGameStarted;
        projection = ViewProjection.Bind(game, dispatcher, static view => view.Player, ApplyPlayer);
    }

    public ObservableCollection<TerminalEntry> Lines { get; } = [];

    public void MoveHistory(int delta)
    {
        if (IsBlocked)
            return;

        var step = Math.Sign(delta);
        if (step == 0)
            return;

        var recalled = step < 0
            ? terminal.History.Previous(Input)
            : terminal.History.Next();
        if (recalled is null)
            return;

        InvalidatePendingCompletion();
        CloseCompletionCore();
        Input = recalled;
    }

    public void ClearInput()
    {
        if (IsBlocked)
            return;
        CloseCompletion();
        terminal.History.ResetNavigation();
        Input = string.Empty;
    }

    public void Dispose()
    {
        disposed = true;
        terminal.ClearRequested -= OnClearRequested;
        if (newGames is not null)
            newGames.GameStarted -= OnGameStarted;
        InvalidatePendingCompletion();
        projection.Dispose();
        subscription.Dispose();
    }

    private void OnClearRequested() => dispatcher.Post(Clear);

    private void OnGameStarted() => dispatcher.Post(Clear);

    private void Clear()
    {
        if (!disposed)
            Lines.Clear();
    }

    private void ApplyPlayer(PlayerView player)
    {
        var user = player.HasRootAccess ? "root" : "guest";
        var directory = string.IsNullOrEmpty(player.CurrentDirectory)
            ? string.Empty
            : $":/{player.CurrentDirectory}";
        Prompt = $"{user}@{player.CurrentServer}{directory} $ ";
    }

    public async Task<bool> CompleteAsync()
    {
        if (IsBlocked)
            return false;

        InvalidatePendingCompletion();
        var version = completionVersion;
        var cancellation = new CancellationTokenSource();
        completionCancellation = cancellation;
        try
        {
            var originalInput = Input;
            var analysis = TerminalCommandParser.AnalyzeCompletion(originalInput);

            IReadOnlyList<string> candidates;
            try
            {
                candidates = await ResolveCandidatesAsync(analysis, cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (Exception)
            {
                return false;
            }

            if (version != completionVersion || !string.Equals(Input, originalInput, StringComparison.Ordinal))
                return false;

            var token = analysis.FinalToken;
            var matches = candidates
                .Where(candidate => candidate.StartsWith(token, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (matches.Length == 0)
                return false;

            if (matches.Length == 1)
            {
                ApplyCompletionInput(ReplaceFinalToken(originalInput, analysis, FormatCandidate(matches[0])));
                return true;
            }

            if (token.Length == 0)
            {
                OpenCompletionPopup(matches);
                return true;
            }

            var commonPrefix = LongestCommonPrefix(matches);
            if (commonPrefix.Length > token.Length)
                ApplyCompletionInput(ReplaceFinalToken(originalInput, analysis, commonPrefix));

            OpenCompletionPopup(matches);
            return true;
        }
        finally
        {
            if (ReferenceEquals(completionCancellation, cancellation))
            {
                completionCancellation = null;
                cancellation.Dispose();
            }
        }
    }

    public void InvalidatePendingCompletion()
    {
        completionVersion++;
        completionCancellation?.Cancel();
        completionCancellation?.Dispose();
        completionCancellation = null;
    }

    public void CloseCompletion()
    {
        InvalidatePendingCompletion();
        CloseCompletionCore();
    }

    public void MoveCompletionHighlight(int delta)
    {
        if (IsBlocked || !IsCompletionOpen || CompletionCandidates.Count == 0 || HighlightedCandidate is null)
            return;

        var currentIndex = 0;
        for (var index = 0; index < CompletionCandidates.Count; index++)
        {
            if (string.Equals(CompletionCandidates[index], HighlightedCandidate, StringComparison.Ordinal))
            {
                currentIndex = index;
                break;
            }
        }

        var nextIndex = Math.Clamp(currentIndex + delta, 0, CompletionCandidates.Count - 1);
        HighlightedCandidate = CompletionCandidates[nextIndex];
    }

    public void AcceptHighlightedCompletion()
    {
        if (IsBlocked || !IsCompletionOpen || HighlightedCandidate is null)
            return;

        AcceptCompletion(HighlightedCandidate);
    }

    public void AcceptCompletion(string candidate)
    {
        if (IsBlocked || !IsCompletionOpen || string.IsNullOrEmpty(candidate))
            return;

        var analysis = TerminalCommandParser.AnalyzeCompletion(Input);
        var updated = ReplaceFinalToken(Input, analysis, FormatCandidate(candidate));
        InvalidatePendingCompletion();
        CloseCompletionCore();
        Input = updated;
    }

    partial void OnInputChanged(string value)
    {
        InvalidatePendingCompletion();
        CloseCompletionCore();
    }

    partial void OnIsBlockedChanged(bool value)
    {
        if (!value)
            return;
        InvalidatePendingCompletion();
        CloseCompletionCore();
    }

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (IsBlocked)
            return;
        InvalidatePendingCompletion();
        CloseCompletionCore();

        var text = Input;
        if (string.IsNullOrWhiteSpace(text))
            return;

        var prompt = Prompt;
        IsSubmitting = true;
        try
        {
            Input = string.Empty;
            Lines.Add(new TerminalEntry($"{prompt}{text}", TerminalEntryKind.Input));
            var entries = await terminal.ExecuteAsync(text);
            foreach (var entry in entries)
                Lines.Add(entry);
        }
        catch (Exception exception)
        {
            Lines.Add(new TerminalEntry(exception.Message, TerminalEntryKind.Error));
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    private async Task<IReadOnlyList<string>> ResolveCandidatesAsync(
        TerminalCompletionTokenAnalysis analysis,
        CancellationToken cancellationToken)
    {
        if (analysis.PrecedingTokens.Count == 0)
            return catalog.GetCompletionCommandNames();

        var descriptor = catalog.FindAvailable(analysis.PrecedingTokens[0]);
        if (descriptor is null)
            return [];

        var argumentIndex = analysis.PrecedingTokens.Count - 1;
        var precedingArguments = analysis.PrecedingTokens.Skip(1).ToArray();
        return await descriptor.GetArgumentCandidatesAsync(
            completionContext,
            precedingArguments,
            argumentIndex,
            analysis.FinalToken,
            cancellationToken);
    }

    private void ApplyCompletionInput(string updated)
    {
        CloseCompletionCore();
        Input = updated;
    }

    private void OpenCompletionPopup(IReadOnlyList<string> candidates)
    {
        CompletionCandidates = candidates;
        HighlightedCandidate = candidates[0];
        IsCompletionOpen = true;
    }

    private void CloseCompletionCore()
    {
        IsCompletionOpen = false;
        CompletionCandidates = [];
        HighlightedCandidate = null;
    }

    private static string FormatCandidate(string candidate) =>
        candidate.EndsWith('/') ? candidate : candidate + " ";

    private static string ReplaceFinalToken(
        string input,
        TerminalCompletionTokenAnalysis analysis,
        string replacement) =>
        analysis.FinalToken.Length == 0
            ? input + replacement
            : input[..analysis.FinalTokenStart] + replacement;

    private static string LongestCommonPrefix(IReadOnlyList<string> candidates)
    {
        var first = candidates[0];
        var length = first.Length;
        for (var index = 1; index < candidates.Count; index++)
        {
            var candidate = candidates[index];
            length = Math.Min(length, candidate.Length);
            for (var position = 0; position < length; position++)
            {
                if (char.ToUpperInvariant(first[position]) != char.ToUpperInvariant(candidate[position]))
                {
                    length = position;
                    break;
                }
            }
        }

        return first[..length];
    }
}
