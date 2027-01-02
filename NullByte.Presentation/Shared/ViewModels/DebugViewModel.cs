using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Globalization;
using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation.Shared.ViewModels;

/// <summary>Developer controls exposed through the shell-level debug drawer.</summary>
public sealed partial class DebugViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly ViewProjection projection;

    public DebugViewModel(IGame game, IDispatcher dispatcher, GameLoopMonitor? loopMonitor = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        LoopMonitor = loopMonitor;
        projection = ViewProjection.Bind(game, dispatcher, static view => view.Player, Apply);
    }

    public GameLoopMonitor? LoopMonitor { get; }

    public bool IsLoopRecordingEnabled
    {
        get => LoopMonitor?.IsEnabled == true;
        set
        {
            if (LoopMonitor is null || LoopMonitor.IsEnabled == value)
                return;

            LoopMonitor.IsEnabled = value;
            OnPropertyChanged();
        }
    }

    [ObservableProperty]
    public partial bool IsPanelVisible { get; set; }

    [ObservableProperty]
    public partial string PlayerMoneyDisplay { get; set; } = "$0.00";

    [ObservableProperty]
    public partial string MoneyToAdd { get; set; } = "100000";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddMoneyCommand))]
    public partial bool IsAddingMoney { get; set; }

    [ObservableProperty]
    public partial string MoneyStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PlayerHackingDisplay { get; set; } = "Level 1 · 0.0 XP";

    [ObservableProperty]
    public partial string HackingLevelToSet { get; set; } = "100";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SetHackingLevelCommand))]
    public partial bool IsSettingHackingLevel { get; set; }

    [ObservableProperty]
    public partial string HackingLevelStatus { get; set; } = string.Empty;

    partial void OnMoneyToAddChanged(string value) => AddMoneyCommand.NotifyCanExecuteChanged();

    partial void OnHackingLevelToSetChanged(string value) => SetHackingLevelCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    private void TogglePanel() => IsPanelVisible = !IsPanelVisible;

    private bool CanAddMoney() => !IsAddingMoney && TryParseMoneyAmount(MoneyToAdd, out _);

    [RelayCommand(CanExecute = nameof(CanAddMoney))]
    private async Task AddMoneyAsync()
    {
        if (IsAddingMoney || !TryParseMoneyAmount(MoneyToAdd, out var amount))
            return;

        IsAddingMoney = true;
        MoneyStatus = string.Empty;
        try
        {
            var result = await game.SendAsync(new EarnMoneyCommand(amount, "debug"), Actor.Ui);
            projection.TryPost(() =>
            {
                if (result.IsSuccess)
                {
                    PlayerMoneyDisplay = FormatMoney(result.Value);
                    MoneyStatus = string.Create(
                        CultureInfo.InvariantCulture,
                        $"Added {FormatMoney(amount)}. Balance: {FormatMoney(result.Value)}.");
                }
                else
                {
                    MoneyStatus = result.Message ?? "Adding money was rejected.";
                }
            });
        }
        catch (Exception exception)
        {
            projection.TryPost(() => MoneyStatus = exception.Message);
        }
        finally
        {
            projection.TryPost(() => IsAddingMoney = false);
        }
    }

    private bool CanSetHackingLevel() =>
        !IsSettingHackingLevel && TryParseHackingLevel(HackingLevelToSet, out _);

    [RelayCommand(CanExecute = nameof(CanSetHackingLevel))]
    private async Task SetHackingLevelAsync()
    {
        if (IsSettingHackingLevel || !TryParseHackingLevel(HackingLevelToSet, out var level))
            return;

        IsSettingHackingLevel = true;
        HackingLevelStatus = string.Empty;
        try
        {
            var result = await game.SendAsync(new SetHackingLevelCommand(level), Actor.Ui);
            projection.TryPost(() =>
            {
                if (result.IsSuccess)
                {
                    var updated = result.Value!;
                    PlayerHackingDisplay = FormatHackingLevel(
                        updated.HackingLevel,
                        updated.HackingExperience);
                    HackingLevelStatus = string.Create(
                        CultureInfo.InvariantCulture,
                        $"Hacking level set to {updated.HackingLevel}.");
                }
                else
                {
                    HackingLevelStatus = result.Message ?? "Setting hacking level was rejected.";
                }
            });
        }
        catch (Exception exception)
        {
            projection.TryPost(() => HackingLevelStatus = exception.Message);
        }
        finally
        {
            projection.TryPost(() => IsSettingHackingLevel = false);
        }
    }

    public void Dispose() => projection.Dispose();

    private void Apply(PlayerView player)
    {
        PlayerMoneyDisplay = FormatMoney(player.Money);
        PlayerHackingDisplay = FormatHackingLevel(
            player.HackingLevel,
            player.HackingExperience);
    }

    private static string FormatMoney(decimal amount) =>
        string.Create(CultureInfo.InvariantCulture, $"${amount:N2}");

    private static string FormatHackingLevel(int level, double experience) =>
        string.Create(CultureInfo.InvariantCulture, $"Level {level} · {experience:0.0} XP");

    private static bool TryParseHackingLevel(string? text, out int level)
    {
        level = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        return int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out level)
            && level >= 1;
    }

    private static bool TryParseMoneyAmount(string? text, out decimal amount)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var trimmed = text.Trim();
        return (decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.CurrentCulture, out amount) && amount > 0m)
            || (decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out amount) && amount > 0m);
    }
}
