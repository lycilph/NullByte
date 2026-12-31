using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Content;
using NullByte.Core.Gameplay.Chronicle;
using System.Collections.Immutable;
using System.Reactive.Linq;
using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels;

public sealed partial class SystemChannelViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly IDispatcher dispatcher;
    private readonly IDisposable events;
    private readonly IDisposable views;
    private IGame runtime;
    private ImmutableArray<string> path = [];
    private long request;
    private long listRequest;
    private bool active;
    private bool disposed;

    public SystemChannelViewModel(IGame game, IDispatcher dispatcher, IRelayCommand? backCommand = null)
    {
        this.game = game;
        this.dispatcher = dispatcher;
        Header = new PageHeaderViewModel("System", backCommand);
        runtime = ActiveRuntime;
        events = game.Events.Subscribe(e =>
        {
            if (e is DialogueSceneQueued or DialogueEntryCompleted)
                dispatcher.Post(() => { if (active && !disposed) _ = RefreshEntriesAsync(); });
        });
        views = game.Views.Subscribe(_ =>
        {
            if (!ReferenceEquals(runtime, ActiveRuntime))
                dispatcher.Post(CheckRuntime);
        });
    }

    private IGame ActiveRuntime => (game as IGameSession)?.Active ?? game;

    public PageHeaderViewModel Header { get; }

    [ObservableProperty]
    public partial ImmutableArray<DialogueEntrySummaryQueryResult> Entries { get; private set; } = [];

    [ObservableProperty]
    public partial DialogueEntrySummaryQueryResult? SelectedEntry { get; private set; }

    [ObservableProperty]
    public partial DialogueConversationQueryResult? Conversation { get; private set; }

    [ObservableProperty]
    public partial string Status { get; private set; } = "Select a topic or transmission.";

    [ObservableProperty]
    public partial bool IsRecording { get; private set; }

    public bool IsConversationVisible => Conversation is not null;

    partial void OnConversationChanged(DialogueConversationQueryResult? value) =>
        OnPropertyChanged(nameof(IsConversationVisible));

    public async Task ActivateAsync()
    {
        if (disposed)
            return;
        active = true;
        runtime = ActiveRuntime;
        await RefreshEntriesAsync(openPending: true);
    }

    public void Deactivate()
    {
        active = false;
        request++;
        listRequest++;
        IsRecording = false;
        ResetConversation();
        Entries = [];
    }

    private void CheckRuntime()
    {
        if (disposed || ReferenceEquals(runtime, ActiveRuntime))
            return;
        runtime = ActiveRuntime;
        request++;
        listRequest++;
        IsRecording = false;
        ResetConversation();
        Entries = [];
        if (active)
            _ = RefreshEntriesAsync(openPending: true);
    }

    private async Task RefreshEntriesAsync(bool openPending = false)
    {
        var owner = runtime;
        var id = ++listRequest;
        try
        {
            var result = await owner.QueryAsync(new GetDialogueEntriesQuery()).ConfigureAwait(false);
            await OnUiAsync(() =>
            {
                if (!IsCurrent(owner) || id != listRequest)
                    return;
                Entries = result.Entries;
                if (SelectedEntry is { } selected)
                {
                    SelectedEntry = Entries.FirstOrDefault(e => e.Id == selected.Id);
                    if (SelectedEntry is null)
                        ResetConversation();
                }
                if (openPending && SelectedEntry is null && Entries.FirstOrDefault(e => e.IsPending) is { } pending)
                    _ = OpenEntryAsync(pending);
            }).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            await OnUiAsync(() => { if (IsCurrent(owner) && id == listRequest) Status = ex.Message; });
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task OpenEntryAsync(DialogueEntrySummaryQueryResult? entry)
    {
        if (!active || disposed || IsRecording || entry is null)
            return;
        SelectedEntry = entry;
        Conversation = null;
        path = [];
        await LoadConversationAsync(entry.Id, path);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SelectReplyAsync(DialogueReplyOptionQueryResult? reply)
    {
        if (!active || disposed || IsRecording || reply is null || SelectedEntry is null ||
            Conversation is null || !Conversation.Replies.Any(r => r.Id == reply.Id))
            return;
        await LoadConversationAsync(SelectedEntry.Id, path.Add(reply.Id));
    }

    private async Task LoadConversationAsync(string entryId, ImmutableArray<string> nextPath)
    {
        var owner = runtime;
        var id = ++request;
        Status = "Loading transmission…";
        try
        {
            var result = await owner.QueryAsync(new GetDialogueConversationQuery(entryId, nextPath)).ConfigureAwait(false);
            var complete = false;
            await OnUiAsync(() =>
            {
                if (!IsCurrent(owner) || id != request)
                    return;
                if (result is null)
                {
                    Status = "This transmission is no longer available.";
                    return;
                }
                path = nextPath;
                Conversation = result;
                Status = result.IsComplete ? "Conversation complete." : "Awaiting response.";
                complete = result.IsComplete && !(SelectedEntry?.Kind == DialogueEntryKind.Scene && SelectedEntry.IsCompleted);
                if (complete)
                    IsRecording = true;
            }).ConfigureAwait(false);
            if (!complete || !IsCurrent(owner) || id != request)
                return;
            var recorded = await owner.SendAsync(new CompleteDialogueEntryCommand(entryId, nextPath), Actor.Ui)
                .ConfigureAwait(false);
            await OnUiAsync(() =>
            {
                if (!IsCurrent(owner) || id != request)
                    return;
                IsRecording = false;
                Status = recorded.IsSuccess ? "Conversation recorded." : recorded.Message ?? "Unable to record conversation.";
                if (recorded.IsSuccess && SelectedEntry is { } selected)
                    SelectedEntry = selected with { IsCompleted = true, IsPending = false };
            }).ConfigureAwait(false);
            if (recorded.IsSuccess)
                await OnUiAsync(() => { if (IsCurrent(owner)) _ = RefreshEntriesAsync(); }).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            await OnUiAsync(() =>
            {
                if (IsCurrent(owner) && id == request)
                {
                    IsRecording = false;
                    Status = ex.Message;
                }
            });
        }
    }

    private bool IsCurrent(IGame owner) => active && !disposed && ReferenceEquals(owner, ActiveRuntime);

    private void ResetConversation()
    {
        SelectedEntry = null;
        Conversation = null;
        path = [];
        Status = "Select a topic or transmission.";
    }

    private Task OnUiAsync(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.Post(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception ex) { completion.SetException(ex); }
        });
        return completion.Task;
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        active = false;
        events.Dispose();
        views.Dispose();
    }
}
