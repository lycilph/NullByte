using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;

namespace NullByte.Presentation.ViewModels;

public sealed record EnhancedJournalEntry(
    long EntryId,
    string Text,
    ProgressionScope Scope,
    bool IsUnseen);

public sealed partial class EnhancedJournalViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly IDispatcher dispatcher;
    private readonly IDisposable subscription;
    private bool isMarking;
    private int disposed;

    [ObservableProperty]
    public partial IReadOnlyList<EnhancedJournalEntry> Entries { get; set; } = [];

    [ObservableProperty]
    public partial int EntryCount { get; set; }

    [ObservableProperty]
    public partial bool HasUnseenEntries { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public EnhancedJournalViewModel(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        this.dispatcher = dispatcher;
        subscription = game.Views.Subscribe(view => dispatcher.Post(() => Apply(view.Narrative)));
        Apply(game.Current.Narrative);
    }

    public async Task MarkSeenAsync(CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref disposed) != 0 || isMarking)
            return;

        var unseen = game.Current.Narrative.Entries
            .Where(entry => !entry.Seen)
            .Select(entry => entry.EntryId)
            .ToArray();
        if (unseen.Length == 0)
            return;

        isMarking = true;
        dispatcher.Post(() => Status = string.Empty);
        try
        {
            foreach (var entryId in unseen)
            {
                var result = await game.SendAsync(
                    new MarkNarrativeSeenCommand(entryId),
                    Actor.Ui,
                    cancellationToken).ConfigureAwait(false);
                if (!result.IsSuccess)
                {
                    SetStatus(result.Message ?? "Unable to mark narrative entry seen.");
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message);
        }
        finally
        {
            isMarking = false;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        subscription.Dispose();
    }

    private void Apply(NarrativeView narrative)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        Entries = narrative.Entries.IsDefaultOrEmpty
            ? []
            : narrative.Entries
                .Select(entry => new EnhancedJournalEntry(
                    entry.EntryId,
                    entry.Text,
                    entry.Scope,
                    !entry.Seen))
                .ToArray();
        EntryCount = Entries.Count;
        HasUnseenEntries = Entries.Any(entry => entry.IsUnseen);
    }

    private void SetStatus(string status) => dispatcher.Post(() => Status = status);
}
