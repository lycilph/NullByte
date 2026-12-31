using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Gameplay.Factions;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;

public sealed record ChannelMessageViewModel(
    string Sender,
    string Text,
    bool IsOwn = false,
    bool IsWarning = false);

public sealed record FactionRequirementRowViewModel(
    string Label,
    string Current,
    string Required,
    bool IsMet)
{
    public string DetailText => $"{Label}: {Current} / {Required} — {(IsMet ? "Met" : "Unmet")}";

    public string StatusText => IsMet ? "Met" : "Unmet";

    public string LineText => $"{(IsMet ? "✓" : "✗")} {DetailText}";
}

public sealed partial class FactionWorkOptionViewModel : ObservableObject
{
    public FactionWorkOptionViewModel(
        FactionWorkKind kind,
        string label,
        bool isStop,
        bool isEnabled)
    {
        Kind = kind;
        Label = label;
        IsStop = isStop;
        IsEnabled = isEnabled;
    }

    public FactionWorkKind Kind { get; }

    [ObservableProperty]
    public partial string Label { get; set; }

    [ObservableProperty]
    public partial bool IsStop { get; set; }

    [ObservableProperty]
    public partial bool IsEnabled { get; set; }
}

public sealed record FactionOfferViewModel(
    string Name,
    string PriceText,
    string StateText);

public enum ChannelState
{
    Member,
    Invited,
    Closed,
    Sealed
}
