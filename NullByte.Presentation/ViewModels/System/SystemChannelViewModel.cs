using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.Narrative;
using System.Collections.ObjectModel;
using System.Collections.Immutable;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Dialogue;

/// <summary>Presentation state and interaction for the shell-level SYSTEM channel.</summary>
public sealed partial class SystemChannelViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly Dispatcher dispatcher;
    private ImmutableArray<string> selectedReplyIds = [];
    private bool isCompleting;
    private bool hasCompletedInitialEntryLoad;
    private int disposed;

    public SystemChannelViewModel(
        IGameSession session,
        INarrativeCatalogProvider? narrativeCatalogProvider = null)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        var heroImage = narrativeCatalogProvider?.Load().Images
            .FirstOrDefault(image => image.Id == "system-communication");
        HeroImageUri = heroImage is null
            ? null
            : new Uri($"pack://siteoforigin:,,,/Content/{heroImage.Source}", UriKind.Absolute);
        HeroImageAltText = heroImage?.AltText ?? "SYSTEM channel";

        session.Changed += OnSessionChanged;
        _ = RefreshEntriesAsync();
    }

    public event Action? ReturnRequested;

    public ObservableCollection<DialogueEntrySummary> Entries { get; } = [];

    public Uri? HeroImageUri { get; }

    public string HeroImageAltText { get; }

    [ObservableProperty]
    public partial DialogueEntrySummary? SelectedEntry { get; set; }

    [ObservableProperty]
    public partial DialogueConversationView? Conversation { get; set; }

    [ObservableProperty]
    public partial bool IsConversationVisible { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "Select a topic or pending transmission.";

    [RelayCommand]
    private async Task RefreshEntriesAsync()
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        var game = session.Current;
        DialogueEntrySummary? initialPendingEntry = null;
        try
        {
            await InvokeOnDispatcherAsync(() => IsLoading = true);
            var entries = await session.Queries.QueryAsync(new GetDialogueEntriesQuery()).ConfigureAwait(false);
            if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current))
                return;

            await InvokeOnDispatcherAsync(() =>
            {
                ReconcileEntries(entries);

                if (!hasCompletedInitialEntryLoad)
                {
                    hasCompletedInitialEntryLoad = true;
                    initialPendingEntry = Entries.FirstOrDefault(entry => entry.IsPending);

                    if (initialPendingEntry is not null)
                    {
                        SelectedEntry = initialPendingEntry;
                        selectedReplyIds = [];
                        IsConversationVisible = true;
                    }
                }

                if (!IsConversationVisible)
                    StatusMessage = Entries.Count == 0
                        ? "No topics or pending transmissions are available."
                        : "Select a topic or pending transmission.";
            });

            if (initialPendingEntry is not null)
                await LoadConversationAsync();
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            await InvokeOnDispatcherAsync(() => StatusMessage = exception.Message);
        }
        finally
        {
            if (Volatile.Read(ref disposed) == 0)
                await InvokeOnDispatcherAsync(() => IsLoading = false);
        }
    }

    [RelayCommand]
    private async Task OpenEntryAsync(DialogueEntrySummary? entry)
    {
        if (entry is null || Volatile.Read(ref disposed) != 0)
            return;

        SelectedEntry = entry;
        selectedReplyIds = [];
        IsConversationVisible = true;
        await LoadConversationAsync();
    }

    [RelayCommand]
    private async Task SelectReplyAsync(DialogueReplyOption? reply)
    {
        if (reply is null || SelectedEntry is null || Conversation is null || Conversation.IsComplete)
            return;

        selectedReplyIds = selectedReplyIds.Add(reply.Id);
        await LoadConversationAsync();
    }

    private void ReturnToEntries()
    {
        SelectedEntry = null;
        Conversation = null;
        selectedReplyIds = [];
        IsConversationVisible = false;
        StatusMessage = "Select a topic or pending transmission.";
    }

    [RelayCommand]
    private void Return() => ReturnRequested?.Invoke();

    [RelayCommand]
    private void Escape()
    {
        if (IsConversationVisible)
            ReturnToEntries();
        else
            Return();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        session.Changed -= OnSessionChanged;
    }

    private void ReconcileEntries(IReadOnlyList<DialogueEntrySummary> updatedEntries)
    {
        for (var targetIndex = 0; targetIndex < updatedEntries.Count; targetIndex++)
        {
            var updatedEntry = updatedEntries[targetIndex];
            var existingIndex = -1;

            for (var index = targetIndex; index < Entries.Count; index++)
            {
                if (Entries[index].Id == updatedEntry.Id)
                {
                    existingIndex = index;
                    break;
                }
            }

            if (existingIndex < 0)
            {
                Entries.Insert(targetIndex, updatedEntry);
                continue;
            }

            if (existingIndex != targetIndex)
                Entries.Move(existingIndex, targetIndex);

            if (!Equals(Entries[targetIndex], updatedEntry))
                Entries[targetIndex] = updatedEntry;
        }

        while (Entries.Count > updatedEntries.Count)
            Entries.RemoveAt(Entries.Count - 1);
    }

    private Task InvokeOnDispatcherAsync(Action action)
    {
        if (dispatcher.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }

        return dispatcher.InvokeAsync(action).Task;
    }

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        if (dispatcher.CheckAccess())
            _ = RefreshEntriesAsync();
        else
            _ = dispatcher.BeginInvoke(new Action(() => _ = RefreshEntriesAsync()));
    }

    private async Task LoadConversationAsync()
    {
        if (SelectedEntry is not { } entry || Volatile.Read(ref disposed) != 0)
            return;

        var game = session.Current;
        try
        {
            var view = await session.Queries.QueryAsync(
                new GetDialogueConversationQuery(entry.Id, selectedReplyIds)).ConfigureAwait(false);

            if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current))
                return;

            await InvokeOnDispatcherAsync(() =>
            {
                Conversation = view;
                StatusMessage = view is null
                    ? "This transmission is no longer available."
                    : view.IsComplete
                        ? "Conversation complete."
                        : "Awaiting response.";
            });

            if (view?.IsComplete == true &&
                !(entry.Kind == DialogueEntryKind.Scene && entry.IsCompleted))
                await CompleteEntryAsync(entry, game);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            await InvokeOnDispatcherAsync(() => StatusMessage = exception.Message);
        }
    }

    private async Task CompleteEntryAsync(DialogueEntrySummary entry, IGame game)
    {
        if (isCompleting || !ReferenceEquals(game, session.Current))
            return;

        isCompleting = true;
        try
        {
            var result = await game.SubmitAsync(
                new CompleteDialogueEntryCommand(entry.Id, entry.Kind, selectedReplyIds),
                new Actor(ActorKind.Ui, string.Empty)).ConfigureAwait(false);

            if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current))
                return;

            if (!result.IsSuccess)
            {
                await dispatcher.InvokeAsync(() => StatusMessage = result.Message ?? "The conversation could not be recorded.");
                return;
            }

            await InvokeOnDispatcherAsync(() =>
            {
                if (SelectedEntry is { } current && current.Id == entry.Id)
                    SelectedEntry = current with { IsCompleted = true, IsPending = false };
                StatusMessage = "Conversation recorded.";
            });

            await RefreshEntriesAsync();
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            await InvokeOnDispatcherAsync(() => StatusMessage = exception.Message);
        }
        finally
        {
            isCompleting = false;
        }
    }
}
