using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;

public sealed partial class FactionsPageViewModel : ActivityPageViewModel
{
    private readonly IReadOnlyDictionary<string, ChannelScript> channelScripts;
    private readonly Func<string, Task<bool>>? openBroker;
    private readonly Dictionary<string, FactionStandingQueryResult> factionsById = new(StringComparer.OrdinalIgnoreCase);
    private ImmutableArray<string> unlocked = [];
    private ActivityView? lastActivity;
    private string? pendingChannelId;

    public FactionsPageViewModel(
        IGameSession session,
        ActivityPresenter activity,
        IDispatcher dispatcher,
        Func<string, Task<bool>>? openBroker = null,
        IReadOnlyDictionary<string, ChannelScript>? channelScripts = null)
        : base(session, activity, dispatcher)
    {
        this.openBroker = openBroker;
        this.channelScripts = channelScripts ?? ChannelContent.LoadEmbedded();
        Title = "Backchannel";
    }

    public ObservableCollection<ChannelViewModel> Channels { get; } = [];

    [ObservableProperty]
    public partial ChannelViewModel? SelectedChannel { get; set; }

    public bool CanOpenBroker =>
        SelectedChannel is not null &&
        openBroker is not null &&
        unlocked.Contains(UnlockIds.AugmentationsInspect, StringComparer.Ordinal);

    public string BrokerHint => SelectedChannel is null
        ? string.Empty
        : openBroker is null
            ? "The Augmentations page is unavailable."
            : !unlocked.Contains(UnlockIds.AugmentationsInspect, StringComparer.Ordinal)
                ? "Requires the Augmentations page."
                : string.Empty;

    public bool HasBrokerHint => BrokerHint.Length > 0;

    public void SelectChannelOnActivation(string? factionId)
    {
        pendingChannelId = string.IsNullOrWhiteSpace(factionId) ? null : factionId.Trim();
        if (pendingChannelId is not null)
        {
            var existing = Channels.FirstOrDefault(channel =>
                string.Equals(channel.Id, pendingChannelId, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                SelectedChannel = existing;
                RefreshSelectedChannelState();
            }
        }
    }

    protected override bool BelongsToPage(ActivityTarget target) => target is ActivityTarget.FactionWork;

    protected override void OnActivated()
    {
        if (pendingChannelId is null && Session.Current.Activity?.Target is ActivityTarget.FactionWork work)
            pendingChannelId = work.FactionId;
    }

    protected override void OnRuntimeReplaced()
    {
        lock (factionsById)
            factionsById.Clear();
        unlocked = [];
        lastActivity = null;
        pendingChannelId = null;
        Channels.Clear();
        SelectedChannel = null;
        Title = "Backchannel";
        SetContextStatus(string.Empty);
        NotifyBrokerState();
    }

    protected override void ClearPendingSelection() => pendingChannelId = null;

    protected override async Task LoadCoreAsync(long expectedGeneration, IGame runtime)
    {
        var factions = await Session.QueryAsync(new GetFactionsQuery()).ConfigureAwait(false);
        var augmentations = await Session.QueryAsync(new GetAugmentationCatalogQuery()).ConfigureAwait(false);
        PostLoad(expectedGeneration, runtime, () => ApplyCatalog(factions, augmentations));
    }

    protected override void ApplyCatalog(ActivityCatalogQueryResult catalog)
    {
    }

    protected override void OnGameEvent(GameEvent gameEvent)
    {
        if (gameEvent is FactionInvited or FactionJoined)
            RequestReload();
    }

    protected override void ApplyView(GameView view)
    {
        lastActivity = view.Activity;
        unlocked = view.Unlocks.Unlocked;
        RefreshSelectedChannelState();
        NotifyBrokerState();
    }

    protected override void OnSharedActivityChanged(string? propertyName) => RefreshSelectedChannelState();

    protected override void OnBusyChanged() => RefreshSelectedChannelState();

    [RelayCommand]
    private void SelectChannel(ChannelViewModel? channel)
    {
        if (channel is not null)
            SelectedChannel = channel;
    }

    [RelayCommand]
    private async Task JoinChannelAsync()
    {
        if (SelectedChannel is not { CanJoin: true } channel)
            return;
        await StartAsync(new JoinFactionCommand(channel.Id), failureFallback: "Unable to join the faction.");
    }

    [RelayCommand]
    private async Task ToggleWorkAsync(FactionWorkOptionViewModel? option)
    {
        if (option is null || SelectedChannel is null || !option.IsEnabled)
            return;

        if (option.IsStop)
        {
            await Activity.StopCommand.ExecuteAsync(null);
            return;
        }

        if (SelectedChannel.State != ChannelState.Member ||
            !unlocked.Contains(UnlockIds.FactionsManage, StringComparer.Ordinal) ||
            IsInteractionBusy ||
            lastActivity is not null)
        {
            return;
        }

        await StartAsync(
            new StartFactionWorkCommand(SelectedChannel.Id, option.Kind, ActivityMode.Focused),
            failureFallback: "Unable to start faction work.");
    }

    [RelayCommand]
    private async Task OpenBrokerAsync()
    {
        if (!CanOpenBroker || openBroker is null || SelectedChannel is null)
            return;

        if (!await openBroker(SelectedChannel.Id))
            SetPageStatus("The Augmentations page is unavailable.");
    }

    private void ApplyCatalog(FactionsQueryResult factionsResult, AugmentationCatalogQueryResult augmentations)
    {
        lock (factionsById)
        {
            factionsById.Clear();
            foreach (var faction in factionsResult.Factions)
                factionsById[faction.Id] = faction;
        }

        var scriptLookup = channelScripts;
        var desired = new List<ChannelViewModel>();
        foreach (var faction in factionsResult.Factions
                     .OrderBy(faction => StateOf(faction))
                     .ThenBy(faction => faction.Name, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(faction => faction.Id, StringComparer.OrdinalIgnoreCase))
        {
            desired.Add(BuildChannel(faction, factionsResult, augmentations, scriptLookup));
        }

        ReconcileChannels(desired);
    }

    private ChannelViewModel BuildChannel(
        FactionStandingQueryResult faction,
        FactionsQueryResult factions,
        AugmentationCatalogQueryResult augmentations,
        IReadOnlyDictionary<string, ChannelScript> scripts)
    {
        var state = StateOf(faction);
        var channel = Channels.FirstOrDefault(existing =>
            string.Equals(existing.Id, faction.Id, StringComparison.OrdinalIgnoreCase))
            ?? new ChannelViewModel(faction.Id, faction.Name);
        channel.Name = faction.Name;
        channel.Description = faction.Description;
        channel.State = state;
        channel.StateText = state switch
        {
            ChannelState.Member => "Member",
            ChannelState.Invited => "Invitation waiting",
            ChannelState.Closed => "Closed",
            _ => "Sealed"
        };
        channel.WorkKinds = faction.WorkKinds.IsDefault ? [] : faction.WorkKinds;
        channel.ReputationText = faction.Reputation.ToString("0.##", CultureInfo.InvariantCulture);
        channel.FavorText = faction.Favor.ToString("0.##", CultureInfo.InvariantCulture);
        channel.ShowJoinButton = state == ChannelState.Invited;

        var enemyNames = ResolveNames(faction.Enemies.IsDefault ? [] : faction.Enemies, factions);
        var joinedEnemyNames = ResolveNames(
            (faction.Enemies.IsDefault ? [] : faction.Enemies)
                .Where(enemyId => factions.Factions.Any(other =>
                    string.Equals(other.Id, enemyId, StringComparison.OrdinalIgnoreCase) && other.IsJoined)),
            factions);
        channel.ShowEnemyWarning = state == ChannelState.Invited && enemyNames.Count > 0;
        channel.EnemyWarningText = state == ChannelState.Invited && enemyNames.Count > 0
            ? $"Joining {faction.Name} closes {string.Join(", ", enemyNames)}."
            : state == ChannelState.Closed && joinedEnemyNames.Count > 0
                ? $"Closed — you belong to {string.Join(", ", joinedEnemyNames)}."
                : string.Empty;

        var script = ChannelContent.Resolve(scripts, faction.Id);
        var messages = new List<ChannelMessageViewModel>
        {
            new(faction.Name, faction.Description)
        };
        if (state != ChannelState.Closed)
        {
            foreach (var line in script.Handshake)
                messages.Add(new ChannelMessageViewModel("GATEKEEPER", line));
        }

        if (state == ChannelState.Member)
        {
            messages.Add(new ChannelMessageViewModel("NB-0001", "Joined the channel", IsOwn: true));
            messages.Add(new ChannelMessageViewModel(faction.Name, script.WorkPrompt));
        }
        else if (state == ChannelState.Invited && channel.ShowEnemyWarning)
        {
            messages.Add(new ChannelMessageViewModel("SYSTEM", channel.EnemyWarningText, IsWarning: true));
        }
        else if (state == ChannelState.Closed)
        {
            var text = channel.EnemyWarningText.Length > 0
                ? channel.EnemyWarningText
                : "Closed by a faction conflict.";
            messages.Add(new ChannelMessageViewModel("SYSTEM", text, IsWarning: true));
        }

        channel.ReplaceMessages(messages);
        channel.ReplaceRequirements(
            (faction.Requirements.IsDefault ? [] : faction.Requirements)
                .Select(row => new FactionRequirementRowViewModel(row.Label, row.Current, row.Required, row.IsMet)));
        channel.ReplaceOffers(
            augmentations.Offers
                .Where(offer => !offer.Repeatable &&
                    !offer.SellerFactionIds.IsDefault &&
                    offer.SellerFactionIds.Contains(faction.Id, StringComparer.OrdinalIgnoreCase) &&
                    offer.Availability != AugmentationAvailability.AlreadyOwned)
                .Select(offer => new FactionOfferViewModel(
                    offer.Name,
                    string.Create(CultureInfo.InvariantCulture, $"${offer.Price:N0}"),
                    OfferStateText(offer.Availability))));
        return channel;
    }

    private void ReconcileChannels(List<ChannelViewModel> desired)
    {
        var existing = Channels.ToDictionary(channel => channel.Id, StringComparer.OrdinalIgnoreCase);
        var desiredIds = desired.Select(channel => channel.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var index = Channels.Count - 1; index >= 0; index--)
        {
            if (!desiredIds.Contains(Channels[index].Id))
            {
                existing.Remove(Channels[index].Id);
                Channels.RemoveAt(index);
            }
        }

        for (var index = 0; index < desired.Count; index++)
        {
            var row = desired[index];
            if (!existing.TryGetValue(row.Id, out var current))
            {
                current = row;
                existing[row.Id] = current;
                Channels.Insert(index, current);
            }
            else
            {
                var currentIndex = Channels.IndexOf(current);
                if (currentIndex != index)
                    Channels.Move(currentIndex, index);
            }
        }

        var previousId = SelectedChannel?.Id;
        var targetId = pendingChannelId ?? previousId;
        pendingChannelId = null;
        var selection = Channels.FirstOrDefault(channel =>
            string.Equals(channel.Id, targetId, StringComparison.OrdinalIgnoreCase))
            ?? Channels.FirstOrDefault();
        SelectedChannel = selection;
        foreach (var channel in Channels)
            channel.IsSelected = ReferenceEquals(channel, selection);
        RefreshSelectedChannelState();
        NotifyBrokerState();
    }

    private void RefreshSelectedChannelState()
    {
        var channel = SelectedChannel;
        if (channel is null)
        {
            SetContextStatus(string.Empty);
            return;
        }

        var activity = lastActivity;
        var target = activity?.Target as ActivityTarget.FactionWork;
        var hasManage = unlocked.Contains(UnlockIds.FactionsManage, StringComparer.Ordinal);
        var busy = IsInteractionBusy;
        var options = new List<FactionWorkOptionViewModel>();
        if (channel.State == ChannelState.Member)
        {
            foreach (var kind in channel.WorkKinds)
            {
                var sameFaction = target is not null &&
                    string.Equals(target.FactionId, channel.Id, StringComparison.OrdinalIgnoreCase);
                var sameKind = sameFaction && target!.WorkKind == kind;
                var enabled = hasManage && !busy && (sameKind || activity is null);
                options.Add(new FactionWorkOptionViewModel(
                    kind,
                    sameKind ? $"Stop {WorkKindLabel(kind).ToLowerInvariant()} work" : $"Run {WorkKindLabel(kind).ToLowerInvariant()} work",
                    sameKind,
                    enabled));
            }
        }

        channel.SyncWorkOptions(options);
        channel.CanJoin = channel.State == ChannelState.Invited && hasManage && !busy;
        Title = $"# {channel.Name}";

        var runningThisFaction = target is not null &&
            string.Equals(target.FactionId, channel.Id, StringComparison.OrdinalIgnoreCase);
        channel.ShowShiftGain = runningThisFaction && activity is not null;
        channel.ShiftGainText = channel.ShowShiftGain
            ? string.Create(CultureInfo.InvariantCulture, $"+{activity!.FactionReputationGained:0.##} this shift")
            : string.Empty;

        string contextStatus;
        if (activity is null)
        {
            var parts = new List<string>();
            if (channel.State == ChannelState.Invited && channel.ShowEnemyWarning)
                parts.Add(channel.EnemyWarningText);
            if ((channel.State == ChannelState.Invited || channel.State == ChannelState.Member) && !hasManage)
                parts.Add("Requires Manage factions (factions.manage).");
            contextStatus = string.Join(" ", parts);
        }
        else if (runningThisFaction && target is not null)
        {
            contextStatus = $"{WorkKindLabel(target.WorkKind)} work is running.";
        }
        else
        {
            var label = Activity.ActivityLabel;
            contextStatus = label.Length > 0 ? $"{label} is running." : "Another activity is running.";
        }

        SetContextStatus(contextStatus);
    }

    private void NotifyBrokerState()
    {
        OnPropertyChanged(nameof(CanOpenBroker));
        OnPropertyChanged(nameof(BrokerHint));
        OnPropertyChanged(nameof(HasBrokerHint));
    }

    private List<string> ResolveNames(IEnumerable<string> factionIds, FactionsQueryResult factions)
    {
        var names = new List<string>();
        foreach (var factionId in factionIds)
        {
            var match = factions.Factions.FirstOrDefault(faction =>
                string.Equals(faction.Id, factionId, StringComparison.OrdinalIgnoreCase));
            names.Add(match?.Name ?? factionId);
        }
        return names;
    }

    private static ChannelState StateOf(FactionStandingQueryResult faction)
    {
        if (faction.IsJoined)
            return ChannelState.Member;
        if (faction.IsBlockedByEnemy)
            return ChannelState.Closed;
        if (faction.IsInvited)
            return ChannelState.Invited;
        return ChannelState.Sealed;
    }

    private static string WorkKindLabel(FactionWorkKind kind) => kind switch
    {
        FactionWorkKind.Hacking => "Hacking",
        FactionWorkKind.Field => "Field",
        FactionWorkKind.Security => "Security",
        _ => kind.ToString()
    };

    private static string OfferStateText(AugmentationAvailability availability) => availability switch
    {
        AugmentationAvailability.Available => "Available",
        AugmentationAvailability.NeedsReputation => "Needs reputation",
        AugmentationAvailability.NeedsMoney => "Needs money",
        AugmentationAvailability.MissingPrerequisites => "Needs prerequisites",
        AugmentationAvailability.NeedsFactionMembership => "Join faction",
        AugmentationAvailability.AlreadyOwned => "Owned",
        _ => availability.ToString()
    };

    partial void OnSelectedChannelChanged(ChannelViewModel? value)
    {
        foreach (var channel in Channels)
            channel.IsSelected = ReferenceEquals(channel, value);
        RefreshSelectedChannelState();
        NotifyBrokerState();
    }
}
