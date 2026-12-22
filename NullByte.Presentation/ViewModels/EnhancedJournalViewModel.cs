using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Projection;

namespace NullByte.Presentation.ViewModels;

public sealed record EnhancedJournalEntry(
    long EntryId,
    string Text,
    Lifetime Lifetime,
    bool IsUnseen);

public sealed partial class EnhancedJournalViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly ViewProjection projection;
    private bool isMarking;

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
        projection = ViewProjection.Bind(game, dispatcher, static view => view.Narrative, Apply);
    }

    public async Task MarkSeenAsync(CancellationToken cancellationToken = default)
    {
        if (projection.IsDisposed || isMarking)
            return;

        var unseen = game.Current.Narrative.Entries
            .Where(entry => !entry.Seen)
            .Select(entry => entry.EntryId)
            .ToArray();
        if (unseen.Length == 0)
            return;

        isMarking = true;
        if (!projection.TryPost(() => Status = string.Empty))
        {
            isMarking = false;
            return;
        }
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

    public void Dispose() => projection.Dispose();

    private void Apply(NarrativeView narrative)
    {
        Entries = narrative.Entries.IsDefaultOrEmpty
            ? []
            : narrative.Entries
                .Select(entry => new EnhancedJournalEntry(
                    entry.EntryId,
                    entry.Text,
                    entry.Lifetime,
                    !entry.Seen))
                .ToArray();
        EntryCount = Entries.Count;
        HasUnseenEntries = Entries.Any(entry => entry.IsUnseen);
    }

    private void SetStatus(string status) => projection.TryPost(() => Status = status);
}
