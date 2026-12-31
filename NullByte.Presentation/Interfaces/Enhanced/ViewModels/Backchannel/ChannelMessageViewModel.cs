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
}

public sealed record FactionWorkOptionViewModel(
    NullByte.Core.Gameplay.Factions.FactionWorkKind Kind,
    string Label,
    bool IsStop,
    bool IsEnabled);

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
