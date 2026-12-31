using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Gameplay.Augmentations;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;

public enum SellerGroupSection
{
    Joined,
    Any,
    Other
}

public sealed class AugmentationEffectFormatting
{
    public static string Label(AugmentationModifier modifier) => modifier switch
    {
        AugmentationModifier.HackingSkill => "hacking level",
        AugmentationModifier.HackingExperience => "hacking XP",
        AugmentationModifier.HackingChance => "hacking chance",
        AugmentationModifier.HackingSpeed => "hacking speed",
        AugmentationModifier.HackingMoney => "hacking money",
        AugmentationModifier.HackingGrow => "hacking grow",
        AugmentationModifier.StrengthSkill => "strength level",
        AugmentationModifier.DefenseSkill => "defense level",
        AugmentationModifier.DexteritySkill => "dexterity level",
        AugmentationModifier.AgilitySkill => "agility level",
        AugmentationModifier.CharismaSkill => "charisma level",
        AugmentationModifier.StrengthExperience => "strength XP",
        AugmentationModifier.DefenseExperience => "defense XP",
        AugmentationModifier.DexterityExperience => "dexterity XP",
        AugmentationModifier.AgilityExperience => "agility XP",
        AugmentationModifier.CharismaExperience => "charisma XP",
        AugmentationModifier.CrimeMoney => "crime money",
        AugmentationModifier.CrimeSuccess => "crime success",
        AugmentationModifier.JobSalary => "job salary",
        AugmentationModifier.JobReputation => "job reputation",
        AugmentationModifier.FactionReputation => "faction reputation",
        AugmentationModifier.BotnetProduction => "botnet production",
        AugmentationModifier.BotnetCost => "botnet cost",
        _ => Humanize(modifier.ToString())
    };

    public static string Format(AugmentationModifier modifier, double multiplier)
    {
        var label = Label(modifier);
        if (modifier == AugmentationModifier.BotnetCost)
        {
            if (multiplier < 1d)
                return string.Create(CultureInfo.InvariantCulture, $"{label} −{(1d - multiplier) * 100d:0.##}%");
            return string.Create(CultureInfo.InvariantCulture, $"{label} +{(multiplier - 1d) * 100d:0.##}%");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{label} ×{multiplier:0.##}");
    }

    private static string Humanize(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        var builder = new System.Text.StringBuilder(value.Length + 4);
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (index > 0 && char.IsUpper(character))
                builder.Append(' ');
            builder.Append(char.ToLowerInvariant(character));
        }
        return builder.ToString();
    }
}

public sealed partial class OfferViewModel : ObservableObject
{
    public OfferViewModel(
        AugmentationOfferQueryResult offer,
        SellerGroupSection section,
        string? groupSellerId,
        string? groupSellerName,
        string sellerName)
    {
        Id = offer.Id;
        Name = offer.Name;
        Description = offer.Description;
        Section = section;
        GroupSellerId = groupSellerId;
        GroupSellerName = groupSellerName ?? sellerName;
        SellerName = sellerName;
        ResolvedSellerId = offer.SellerFactionId;
        IsRepeatable = offer.Repeatable;
        Price = offer.Price;
        ReputationRequired = offer.ReputationRequired;
        QueriedAvailability = offer.Availability;
        InstalledLevel = offer.InstalledLevel;
        QueuedCount = offer.QueuedCount;
        Prerequisites = offer.Prerequisites.IsDefault ? [] : offer.Prerequisites.ToArray();
        PriceText = string.Create(CultureInfo.InvariantCulture, $"${offer.Price:N0}");
        ReputationRequiredText = string.Create(CultureInfo.InvariantCulture, $"{offer.ReputationRequired:0.##} reputation");
        EffectsText = offer.Effects.IsDefaultOrEmpty
            ? "No effects"
            : string.Join(", ", offer.Effects.Select(effect =>
                AugmentationEffectFormatting.Format(effect.Modifier, effect.Multiplier)));
    }

    public string Id { get; }

    public string Name { get; }

    public string Description { get; }

    public SellerGroupSection Section { get; }

    public string? GroupSellerId { get; }

    public string GroupSellerName { get; }

    public string SellerName { get; }

    public string ResolvedSellerId { get; }

    public bool IsRepeatable { get; }

    public decimal Price { get; }

    public double ReputationRequired { get; }

    public AugmentationAvailability QueriedAvailability { get; }

    public int InstalledLevel { get; }

    public int QueuedCount { get; }

    public string[] Prerequisites { get; }

    public string PriceText { get; }

    public string ReputationRequiredText { get; }

    public string EffectsText { get; }

    [ObservableProperty]
    public partial string StateText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool CanBuy { get; set; }

    [ObservableProperty]
    public partial bool HasJoinLink { get; set; }

    [ObservableProperty]
    public partial string JoinText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string JoinTarget { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool CanLink { get; set; }

    [ObservableProperty]
    public partial string JoinHint { get; set; } = string.Empty;

    public string AutomationName => $"{Name}, {StateText}";
}

public sealed partial class SellerGroupViewModel : ObservableObject
{
    public SellerGroupViewModel(
        string key,
        string title,
        SellerGroupSection section,
        string? sellerId,
        string reputationText,
        int offerCount,
        List<OfferViewModel> offers)
    {
        Key = key;
        Title = title;
        Section = section;
        SellerId = sellerId;
        ReputationText = reputationText;
        OfferCount = offerCount;
        Offers = offers;
    }

    public string Key { get; }

    public string Title { get; }

    public SellerGroupSection Section { get; }

    public string? SellerId { get; }

    [ObservableProperty]
    public partial string ReputationText { get; set; }

    [ObservableProperty]
    public partial int OfferCount { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public List<OfferViewModel> Offers { get; set; }
}

public sealed record InstalledAugmentationViewModel(string Name, string LevelText);

public sealed record InstallLevelViewModel(string Name, string LevelText);

public sealed record FavorPreviewRowViewModel(string FactionName, string BeforeText, string AfterText);
