using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using NullByte.Presentation.ViewModels.Workspace.Activities;
using System.Collections.ObjectModel;

namespace NullByte.ViewModels.Workspace;

public sealed partial class FactionsPageViewModel : ActivityPageViewModelBase
{
    public FactionsPageViewModel(IGameSession session) : base(session) { }

    public ObservableCollection<FactionItemViewModel> Factions { get; } = [];

    [ObservableProperty]
    public partial FactionItemViewModel? SelectedFaction { get; set; }

    protected override void OnViewChanged(GameDynamicView view)
    {
        base.OnViewChanged(view);

        // Reputation accrues continuously during faction work and is not part of the
        // configuration-change stamp, so live values come from the dynamic view
        // rather than waiting for the next query reload.
        foreach (var faction in Factions)
        {
            if (view.FactionReputation.TryGetValue(faction.Id, out var reputation))
                faction.Reputation = reputation;
        }
    }

    protected override async Task LoadAsync(IGame game, IGameQueries queries)
    {
        await game.SubmitAsync(
            new EvaluateFactionInvitationsCommand(),
            new Actor(ActorKind.Ui, string.Empty)).ConfigureAwait(false);

        var view = await queries.QueryAsync(new GetFactionStateQuery()).ConfigureAwait(false);
        await ApplyAsync(game, () =>
        {
            var selectedId = SelectedFaction?.Id;
            CollectionSync.Update(
                Factions,
                view.Factions,
                faction => faction.Id,
                item => item.Id,
                faction => new FactionItemViewModel(faction),
                (item, faction) => item.Update(faction));

            SelectedFaction = Factions.FirstOrDefault(item =>
                item.Id.Equals(selectedId, StringComparison.OrdinalIgnoreCase))
                ?? Factions.FirstOrDefault();
        });
    }

    [RelayCommand]
    private async Task JoinSelectedFactionAsync()
    {
        if (SelectedFaction is not { IsInvited: true } faction)
            return;

        await SubmitAsync(
            new JoinFactionCommand(faction.Id),
            "Could not join the faction.");
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task StartFactionWorkAsync(string workKind)
    {
        if (SelectedFaction is not { IsJoined: true } faction)
        {
            Status = "Join a faction before starting faction work.";
            return;
        }

        if (!faction.WorkKinds.Contains(workKind))
        {
            Status = $"{faction.Name} does not offer {workKind.ToString().ToLowerInvariant()} work.";
            return;
        }

        await SubmitAsync(
            new StartFactionWorkCommand(faction.Id, workKind),
            "Could not start faction work.");
    }
}

public sealed partial class FactionItemViewModel : ObservableObject
{
    public FactionItemViewModel(FactionStandingView view)
    {
        Id = view.Id;
        Update(view);
    }

    public string Id { get; }

    public IReadOnlySet<string> WorkKinds { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Description { get; set; } = "";

    [ObservableProperty]
    public partial string RequirementsText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsInvited { get; set; }

    [ObservableProperty]
    public partial bool IsJoined { get; set; }

    [ObservableProperty]
    public partial double Reputation { get; set; }

    [ObservableProperty]
    public partial double Favor { get; set; }

    [ObservableProperty]
    public partial string WorkKindsText { get; set; } = "";

    [ObservableProperty]
    public partial bool HasHackingWork { get; set; }

    [ObservableProperty]
    public partial bool HasFieldWork { get; set; }

    [ObservableProperty]
    public partial bool HasSecurityWork { get; set; }

    public bool CanJoin => IsInvited && !IsJoined;

    public bool CanStartHackingWork => IsJoined && HasHackingWork;

    public bool CanStartFieldWork => IsJoined && HasFieldWork;

    public bool CanStartSecurityWork => IsJoined && HasSecurityWork;

    public string MembershipStatus =>
        IsJoined ? "Member" : IsInvited ? "Invitation received" : "No invitation";

    public void Update(FactionStandingView view)
    {
        Name = view.Name;
        Description = view.Description;
        RequirementsText = view.RequirementsText;
        IsInvited = view.IsInvited;
        IsJoined = view.IsJoined;
        Reputation = view.Reputation;
        Favor = view.Favor;
        WorkKinds = view.WorkKinds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        WorkKindsText = string.Join(" · ", WorkKinds);
        HasHackingWork = WorkKinds.Contains("Hacking");
        HasFieldWork = WorkKinds.Contains("Field");
        HasSecurityWork = WorkKinds.Contains("Security");

        OnPropertyChanged(nameof(MembershipStatus));
        OnPropertyChanged(nameof(CanJoin));
        OnPropertyChanged(nameof(CanStartHackingWork));
        OnPropertyChanged(nameof(CanStartFieldWork));
        OnPropertyChanged(nameof(CanStartSecurityWork));
    }
}
