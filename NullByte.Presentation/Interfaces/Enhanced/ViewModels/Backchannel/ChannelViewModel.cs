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

    [ObservableProperty]
    public partial bool HasRequirements { get; set; }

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
        HasRequirements = Requirements.Count > 0;
    }

    public void ReplaceOffers(IEnumerable<FactionOfferViewModel> offers)
    {
        Offers.Clear();
        foreach (var offer in offers)
            Offers.Add(offer);
    }

    public void SyncWorkOptions(IReadOnlyList<FactionWorkOptionViewModel> desired)
    {
        ArgumentNullException.ThrowIfNull(desired);
        var existing = WorkOptions.ToDictionary(option => option.Kind);
        var desiredKinds = desired.Select(option => option.Kind).ToHashSet();
        for (var index = WorkOptions.Count - 1; index >= 0; index--)
        {
            if (!desiredKinds.Contains(WorkOptions[index].Kind))
            {
                existing.Remove(WorkOptions[index].Kind);
                WorkOptions.RemoveAt(index);
            }
        }

        for (var index = 0; index < desired.Count; index++)
        {
            var row = desired[index];
            if (!existing.TryGetValue(row.Kind, out var current))
            {
                current = row;
                existing[row.Kind] = current;
                WorkOptions.Insert(index, current);
            }
            else
            {
                current.Label = row.Label;
                current.IsStop = row.IsStop;
                current.IsEnabled = row.IsEnabled;
                var currentIndex = WorkOptions.IndexOf(current);
                if (currentIndex != index)
                    WorkOptions.Move(currentIndex, index);
            }
        }
    }
}
