using NullByte.Core.Gameplay.Programs;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.DarkWeb;

public enum ProgramListingFilter
{
    All,
    Network,
    PortOpeners,
    Root,
    Owned
}

public sealed record ProgramBuyPresentation(
    bool CanBuy,
    bool IsUnaffordable,
    string ButtonText,
    string ButtonHelpText,
    string ButtonAutomationName);

public static class ProgramListingAdvisor
{
    public static string CategoryLabel(ProgramCategory category) => category switch
    {
        ProgramCategory.Network => "NETWORK",
        ProgramCategory.PortOpener => "PORT OPENER",
        ProgramCategory.Root => "ROOT",
        _ => "UTILITY"
    };

    public static string FormatMoney(decimal value) =>
        string.Create(CultureInfo.InvariantCulture, $"${value:N0}");

    public static string FormatMoneyExact(decimal value) =>
        string.Create(CultureInfo.InvariantCulture, $"${value:N2}");

    public static ProgramBuyPresentation ResolveBuyPresentation(
        string name,
        decimal price,
        bool isOwned,
        bool hasHostControls,
        decimal money,
        bool isBusy)
    {
        if (isOwned)
        {
            return new ProgramBuyPresentation(
                CanBuy: false,
                IsUnaffordable: false,
                ButtonText: "Acquired",
                ButtonHelpText: "Already owned.",
                ButtonAutomationName: "Acquired - already owned");
        }

        if (!hasHostControls)
        {
            return new ProgramBuyPresentation(
                CanBuy: false,
                IsUnaffordable: false,
                ButtonText: "Locked",
                ButtonHelpText: "Requires host controls (host.controls).",
                ButtonAutomationName: "Locked - requires host controls");
        }

        var priceText = FormatMoney(price);
        if (money < price)
        {
            var shortfallText = FormatMoney(price - money);
            return new ProgramBuyPresentation(
                CanBuy: false,
                IsUnaffordable: true,
                ButtonText: "Can't afford",
                ButtonHelpText: $"Need {shortfallText} more.",
                ButtonAutomationName: $"Can't afford - need {shortfallText} more");
        }

        if (isBusy)
        {
            return new ProgramBuyPresentation(
                CanBuy: false,
                IsUnaffordable: false,
                ButtonText: "Buy",
                ButtonHelpText: "Busy.",
                ButtonAutomationName: "Buy - busy");
        }

        var actionText = $"Buy {name} for {priceText}";
        return new ProgramBuyPresentation(
            CanBuy: true,
            IsUnaffordable: false,
            ButtonText: "Buy",
            ButtonHelpText: actionText + ".",
            ButtonAutomationName: actionText);
    }

    public static bool MatchesFilter(ProgramCategory category, bool isOwned, ProgramListingFilter filter) => filter switch
    {
        ProgramListingFilter.All => true,
        ProgramListingFilter.Network => category == ProgramCategory.Network,
        ProgramListingFilter.PortOpeners => category == ProgramCategory.PortOpener,
        ProgramListingFilter.Root => category == ProgramCategory.Root,
        ProgramListingFilter.Owned => isOwned,
        _ => false
    };

    public static string EmptyMessage(ProgramListingFilter filter) => filter switch
    {
        ProgramListingFilter.All => "No programs are available.",
        ProgramListingFilter.Owned => "You do not own any programs yet.",
        _ => "No programs match this filter."
    };

    public static string EmptyHint(ProgramListingFilter filter) => filter switch
    {
        ProgramListingFilter.All or ProgramListingFilter.Owned => string.Empty,
        _ => "Switch back to All offers."
    };
}
