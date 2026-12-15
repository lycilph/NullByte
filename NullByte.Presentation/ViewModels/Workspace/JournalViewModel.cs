using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation model for the Briefing Path journal: the newest unlocked guide is the
/// hero briefing, earlier guides follow as the progression path. Entries come from
/// <see cref="GetJournalGuideQuery"/> and are only re-queried when the capability
/// signature changes (a milestone grant), never per tick.
/// </summary>
public sealed partial class JournalViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly Dispatcher dispatcher;
    private IDisposable? gameSubscription;
    private string? capabilitySignature;
    private string? seenNewestGuideId;
    private bool isOpened;
    private int disposed;

    public JournalViewModel(IGameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        this.session = session;
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        session.Changed += OnSessionChanged;
        SubscribeToGame(session.Current);
    }

    public ObservableCollection<JournalGuideEntryViewModel> Entries { get; } = [];

    public event Action? ReturnToTerminalRequested;

    [ObservableProperty]
    public partial JournalGuideEntryViewModel? HeroEntry { get; set; }

    [ObservableProperty]
    public partial bool IsFreeplay { get; set; }

    /// <summary>True while a newer guide exists than the one last seen in the journal.</summary>
    [ObservableProperty]
    public partial bool HasNewGuide { get; set; }

    /// <summary>
    /// The journal tab is offered only once <c>host.controls</c> is available — in Tutorial
    /// that is the milestone granted by the first <c>status</c>; Freeplay grants it immediately.
    /// </summary>
    [ObservableProperty]
    public partial bool IsJournalAvailable { get; set; }

    [ObservableProperty]
    public partial string GuideCountText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PathCaptionText { get; set; } = string.Empty;

    public bool HasHeroEntry => HeroEntry is not null && !IsFreeplay;

    public bool ShowFreeplayHero => IsFreeplay && Entries.Count > 0;

    public bool HasEntries => Entries.Count > 0;

    public bool ShowEmptyState => Entries.Count == 0;

    partial void OnHeroEntryChanged(JournalGuideEntryViewModel? value)
    {
        OnPropertyChanged(nameof(HasHeroEntry));
        OnPropertyChanged(nameof(ShowFreeplayHero));
    }

    partial void OnIsFreeplayChanged(bool value)
    {
        OnPropertyChanged(nameof(HasHeroEntry));
        OnPropertyChanged(nameof(ShowFreeplayHero));
    }

    /// <summary>
    /// The workspace reports whether the journal is the visible centre content.
    /// While opened, arrivals are marked seen immediately instead of pulsing the tab dot.
    /// </summary>
    public void SetOpened(bool opened)
    {
        isOpened = opened;
        if (opened && HeroEntry is not null)
        {
            seenNewestGuideId = HeroEntry.Id;
            HasNewGuide = false;
        }
    }

    [RelayCommand]
    private void ReturnToTerminal() => ReturnToTerminalRequested?.Invoke();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        session.Changed -= OnSessionChanged;
        gameSubscription?.Dispose();
        gameSubscription = null;
    }

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        if (dispatcher.CheckAccess())
            SubscribeToGame(game);
        else
            dispatcher.BeginInvoke(() =>
            {
                if (ReferenceEquals(session.Current, game))
                    SubscribeToGame(game);
            });
    }

    private void SubscribeToGame(IGame game)
    {
        if (!ReferenceEquals(session.Current, game))
            return;

        gameSubscription?.Dispose();
        capabilitySignature = null;
        seenNewestGuideId = null;
        isOpened = false;
        ClearEntries();
        gameSubscription = game.Views
            .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
            .Subscribe(
                _ => Refresh(),
                error => System.Diagnostics.Trace.TraceError("Journal view stream failed: {0}", error));
        Refresh();
    }

    /// <summary>Drops the previous run's guides immediately; the reload query repopulates asynchronously.</summary>
    private void ClearEntries()
    {
        Entries.Clear();
        HeroEntry = null;
        IsFreeplay = false;
        HasNewGuide = false;
        IsJournalAvailable = false;
        GuideCountText = string.Empty;
        PathCaptionText = string.Empty;
        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(ShowFreeplayHero));
    }

    private void Refresh()
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        var game = session.Current;
        var view = game.Current;
        IsJournalAvailable = view.AvailableCapabilityIds.Contains("host.controls");
        var signature = view.ProgressionMode + "|" + string.Join(",", view.AvailableCapabilityIds);
        if (string.Equals(signature, capabilitySignature, StringComparison.Ordinal))
            return;

        capabilitySignature = signature;
        _ = LoadAsync(game, view.ProgressionMode);
    }

    private async Task LoadAsync(IGame game, string progressionMode)
    {
        ImmutableArray<JournalGuideEntry> entries;
        try
        {
            entries = await session.Queries.QueryAsync(new GetJournalGuideQuery()).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Could not load journal guides: {0}", exception);
            return;
        }

        if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current))
            return;

        await dispatcher.InvokeAsync(() =>
        {
            if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current))
                return;

            Apply(entries, string.Equals(progressionMode, "Freeplay", StringComparison.Ordinal));
        });
    }

    private void Apply(ImmutableArray<JournalGuideEntry> entries, bool isFreeplay)
    {
        var ordered = entries.OrderBy(entry => entry.PathOrder).ToArray();
        IsFreeplay = isFreeplay;
        Entries.Clear();
        for (var index = 0; index < ordered.Length; index++)
        {
            var isNewest = !isFreeplay && index == ordered.Length - 1;
            Entries.Add(new JournalGuideEntryViewModel(ordered[index], isNewest, isFreeplay));
        }

        HeroEntry = !isFreeplay && Entries.Count > 0 ? Entries[^1] : null;
        GuideCountText = isFreeplay
            ? $"{Entries.Count} guides available"
            : $"{Entries.Count} {(Entries.Count == 1 ? "guide" : "guides")} unlocked";
        PathCaptionText = isFreeplay
            ? $"{Entries.Count} available · browse freely"
            : $"{Entries.Count} unlocked · newest marked NEW";

        if (isFreeplay || HeroEntry is null)
        {
            HasNewGuide = false;
        }
        else if (isOpened)
        {
            seenNewestGuideId = HeroEntry.Id;
            HasNewGuide = false;
        }
        else
        {
            HasNewGuide = !string.Equals(HeroEntry.Id, seenNewestGuideId, StringComparison.Ordinal);
        }

        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(ShowFreeplayHero));
    }
}

/// <summary>Presentation item for one guide entry, in hero and timeline renderings.</summary>
public sealed partial class JournalGuideEntryViewModel : ObservableObject
{
    public JournalGuideEntryViewModel(JournalGuideEntry entry, bool isNewest, bool isFreeplay)
    {
        ArgumentNullException.ThrowIfNull(entry);

        Id = entry.Id;
        Title = entry.Title;
        PathOrder = entry.PathOrder;
        IsNewest = isNewest;
        (Body, Commands) = ParseContent(entry.Content);
        UnlockedByText = isFreeplay
            ? "Granted in Freeplay"
            : entry.UnlockedByMilestoneName is { } milestoneName
                ? $"Unlocked by: {milestoneName}"
                : "Available from session start";
        StatusText = isNewest ? "NEW" : "UNLOCKED";
        MarkerText = isNewest ? "●" : "✓";
        IsExpanded = isNewest;
    }

    public string Id { get; }

    public string Title { get; }

    public string Body { get; }

    public IReadOnlyList<string> Commands { get; }

    public string UnlockedByText { get; }

    public string StatusText { get; }

    public string MarkerText { get; }

    public bool IsNewest { get; }

    public int PathOrder { get; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;

    /// <summary>
    /// Splits authored guide content into body text and the command list following
    /// "Available commands:" (or the singular form), preserving aliases such as "exit (quit)".
    /// </summary>
    internal static (string Body, string[] Commands) ParseContent(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var markerIndex = content.IndexOf("Available commands:", StringComparison.Ordinal);
        var markerLength = "Available commands:".Length;
        if (markerIndex < 0)
        {
            markerIndex = content.IndexOf("Available command:", StringComparison.Ordinal);
            markerLength = "Available command:".Length;
        }

        if (markerIndex < 0)
            return (content.Trim(), []);

        var body = content[..markerIndex].Trim();
        var commandsText = content[(markerIndex + markerLength)..].Trim();
        var commands = commandsText
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(command => command.Trim().TrimEnd('.'))
            .Where(command => command.Length > 0)
            .ToArray();
        return (body, commands);
    }
}
