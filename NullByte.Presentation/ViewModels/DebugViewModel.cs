using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

/// <summary>Developer controls exposed through the shell-level debug drawer.</summary>
public sealed partial class DebugViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly IDisposable subscription;
    private int disposed;

    public DebugViewModel(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        subscription = game.Views.Subscribe(view => dispatcher.Post(() => Apply(view)));
        Apply(game.Current);
    }

    [ObservableProperty]
    public partial bool IsPanelVisible { get; set; }

    [ObservableProperty]
    public partial string PlayerMoneyDisplay { get; set; } = "$0.00";

    [ObservableProperty]
    public partial string MoneyToAdd { get; set; } = "1000000";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddMoneyCommand))]
    public partial bool IsAddingMoney { get; set; }

    [ObservableProperty]
    public partial string MoneyStatus { get; set; } = string.Empty;

    partial void OnMoneyToAddChanged(string value) => AddMoneyCommand.NotifyCanExecuteChanged();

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
            if (Volatile.Read(ref disposed) != 0)
                return;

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
        }
        catch (Exception exception)
        {
            if (Volatile.Read(ref disposed) == 0)
                MoneyStatus = exception.Message;
        }
        finally
        {
            if (Volatile.Read(ref disposed) == 0)
                IsAddingMoney = false;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        subscription.Dispose();
    }

    private void Apply(GameView view)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;
        PlayerMoneyDisplay = FormatMoney(view.Player.Money);
    }

    private static string FormatMoney(decimal amount) =>
        string.Create(CultureInfo.InvariantCulture, $"${amount:N2}");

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
