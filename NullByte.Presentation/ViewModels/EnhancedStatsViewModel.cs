using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Views;
using NullByte.Presentation.Activities;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Persistence;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

public sealed partial class EnhancedStatsViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly IDispatcher dispatcher;
    private readonly ISaveGameService? saves;
    private readonly IDisposable subscription;
    private int disposed;

    [ObservableProperty]
    public partial string MoneyDisplay { get; set; } = "$0.00";

    [ObservableProperty]
    public partial int ServerCount { get; set; }

    [ObservableProperty]
    public partial int HackingLevel { get; set; } = 1;

    [ObservableProperty]
    public partial double HackingExperience { get; set; }

    [ObservableProperty]
    public partial double HackingProgress { get; set; }

    [ObservableProperty]
    public partial string HackingDisplay { get; set; } = "Level 1 · 0.0 XP";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(QuickSaveCommand))]
    public partial bool IsQuickSaving { get; set; }

    [ObservableProperty]
    public partial string QuickSaveStatus { get; set; } = string.Empty;

    public EnhancedStatsViewModel(
        IGame game,
        ActivityPresenter activity,
        IDispatcher dispatcher,
        ISaveGameService? saves = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        this.dispatcher = dispatcher;
        this.saves = saves;
        Activity = activity;
        subscription = game.Views.Subscribe(view => dispatcher.Post(() => Apply(view)));
        Apply(game.Current);
    }

    public ActivityPresenter Activity { get; }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        subscription.Dispose();
    }

    private bool CanQuickSave() => !IsQuickSaving && saves is not null;

    [RelayCommand(CanExecute = nameof(CanQuickSave))]
    private async Task QuickSaveAsync()
    {
        if (saves is null || IsQuickSaving)
            return;

        IsQuickSaving = true;
        QuickSaveStatus = string.Empty;
        try
        {
            await saves.SaveAsync(game, SaveGameService.DefaultSlot);
            QuickSaveStatus = "Quick saved.";
        }
        catch (Exception exception)
        {
            QuickSaveStatus = $"Quick save failed: {exception.Message}";
        }
        finally
        {
            IsQuickSaving = false;
        }
    }

    private void Apply(GameView view)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        MoneyDisplay = string.Create(CultureInfo.InvariantCulture, $"${view.Player.Money:N2}");
        ServerCount = view.Player.DiscoveredServerCount;
        HackingLevel = view.Player.HackingLevel;
        HackingExperience = view.Player.HackingExperience;
        var span = view.Player.HackingExperienceForNextLevel - view.Player.HackingLevelStartExperience;
        HackingProgress = span > 0d
            ? Math.Clamp(
                (view.Player.HackingExperience - view.Player.HackingLevelStartExperience) / span,
                0d,
                1d)
            : 0d;
        HackingDisplay = string.Create(
            CultureInfo.InvariantCulture,
            $"Level {view.Player.HackingLevel} · {view.Player.HackingExperience:0.0} XP");
    }
}
