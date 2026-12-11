using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain.Progression;
using NullByte.Presentation.ViewModels.Workspace.Activities;

namespace NullByte.ViewModels.Workspace;

public sealed partial class FactionsPageViewModel : ActivityPageViewModelBase
{
    public FactionsPageViewModel(IGameSession session) : base(session) { }
    public ObservableCollection<FactionItemViewModel> Factions { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(JoinSelectedFactionCommand))]
    public partial FactionItemViewModel? SelectedFaction { get; set; }

    protected override async Task LoadAsync(IGame game, IGameQueries queries)
    {
        await game.SubmitAsync(new EvaluateFactionInvitationsCommand(), new Actor(ActorKind.Ui, string.Empty)).ConfigureAwait(false);
        var view = await queries.QueryAsync(new GetFactionStateQuery()).ConfigureAwait(false);
        await ApplyAsync(game, () =>
        {
            var selectedId = SelectedFaction?.Id;
            CollectionSync.Update(Factions, view.Factions, x => x.Id, x => x.Id,
                x => new FactionItemViewModel(x), (item, x) => item.Update(x));
            SelectedFaction = Factions.FirstOrDefault(x => x.Id.Equals(selectedId, StringComparison.OrdinalIgnoreCase))
                ?? Factions.FirstOrDefault();
        });
    }

    private bool CanJoinSelectedFaction() => SelectedFaction?.IsInvited == true;

    [RelayCommand(CanExecute = nameof(CanJoinSelectedFaction))]
    private async Task JoinSelectedFactionAsync()
    {
        if (SelectedFaction is not { IsInvited: true } faction) return;
        await SubmitAsync(new JoinFactionCommand(faction.Id), "Could not join the faction.");
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task StartFactionWorkAsync(FactionWorkKind workKind)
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
        await SubmitAsync(new StartFactionWorkCommand(faction.Id, workKind), "Could not start faction work.");
    }

    partial void OnSelectedFactionChanged(FactionItemViewModel? value) => JoinSelectedFactionCommand.NotifyCanExecuteChanged();
}

public sealed partial class FactionItemViewModel : ObservableObject
{
    public FactionItemViewModel(FactionStandingView view) { Id = view.Id; Update(view); }
    public string Id { get; }
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Description { get; set; } = "";
    [ObservableProperty] public partial bool IsInvited { get; set; }
    [ObservableProperty] public partial bool IsJoined { get; set; }
    [ObservableProperty] public partial double Reputation { get; set; }
    [ObservableProperty] public partial double Favor { get; set; }
    [ObservableProperty] public partial string WorkKindsText { get; set; } = "";
    [ObservableProperty] public partial bool HasHackingWork { get; set; }
    [ObservableProperty] public partial bool HasFieldWork { get; set; }
    [ObservableProperty] public partial bool HasSecurityWork { get; set; }
    public string MembershipStatus => IsJoined ? "Member" : IsInvited ? "Invitation received" : "No invitation";

    public void Update(FactionStandingView view)
    {
        Name=view.Name; Description=view.Description; IsInvited=view.IsInvited; IsJoined=view.IsJoined;
        Reputation=view.Reputation; Favor=view.Favor; WorkKindsText=string.Join(" · ",view.WorkKinds);
        HasHackingWork=view.WorkKinds.Contains(nameof(FactionWorkKind.Hacking));
        HasFieldWork=view.WorkKinds.Contains(nameof(FactionWorkKind.Field));
        HasSecurityWork=view.WorkKinds.Contains(nameof(FactionWorkKind.Security));
        OnPropertyChanged(nameof(MembershipStatus));
    }
}
