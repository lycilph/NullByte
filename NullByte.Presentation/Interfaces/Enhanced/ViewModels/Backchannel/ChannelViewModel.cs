using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Gameplay.Factions;
using System.Collections.Immutable;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;

public sealed partial class ChannelViewModel : ObservableObject
{
    public ChannelViewModel(string id, string name)
    {
        Id = id;
        Name = name;
    }

    public string Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string Description { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ChannelState State { get; set; }

    [ObservableProperty]
    public partial string StateText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    public partial bool ShowJoinButton { get; set; }

    [ObservableProperty]
    public partial bool CanJoin { get; set; }

    [ObservableProperty]
    public partial string EnemyWarningText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowEnemyWarning { get; set; }

    [ObservableProperty]
    public partial string ReputationText { get; set; } = "0";

    [ObservableProperty]
    public partial string FavorText { get; set; } = "0";

    [ObservableProperty]
    public partial string ShiftGainText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowShiftGain { get; set; }

    public ObservableCollection<ChannelMessageViewModel> Messages { get; } = [];

    public ObservableCollection<FactionRequirementRowViewModel> Requirements { get; } = [];

    public ObservableCollection<FactionWorkOptionViewModel> WorkOptions { get; } = [];

    public ObservableCollection<FactionOfferViewModel> Offers { get; } = [];

    public ImmutableArray<FactionWorkKind> WorkKinds { get; set; } = [];

    public void ReplaceMessages(IEnumerable<ChannelMessageViewModel> messages)
    {
        Messages.Clear();
        foreach (var message in messages)
            Messages.Add(message);
    }

    public void ReplaceRequirements(IEnumerable<FactionRequirementRowViewModel> requirements)
    {
        Requirements.Clear();
        foreach (var requirement in requirements)
            Requirements.Add(requirement);
    }

    public void ReplaceOffers(IEnumerable<FactionOfferViewModel> offers)
    {
        Offers.Clear();
        foreach (var offer in offers)
            Offers.Add(offer);
    }

    public void ReplaceWorkOptions(IEnumerable<FactionWorkOptionViewModel> options)
    {
        WorkOptions.Clear();
        foreach (var option in options)
            WorkOptions.Add(option);
    }
}
