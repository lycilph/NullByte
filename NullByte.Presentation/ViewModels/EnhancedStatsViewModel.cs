using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using NullByte.Presentation.Activities;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Projection;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

public sealed partial class EnhancedStatsViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly ISaveGameService? saves;
    private readonly ViewProjection projection;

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
    public partial string SkillsDisplay { get; set; } = string.Empty;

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
        this.saves = saves;
        Activity = activity;
        projection = ViewProjection.Bind(game, dispatcher, static view => view, Apply);
    }

    public ActivityPresenter Activity { get; }

    public void Dispose() => projection.Dispose();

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
        SkillsDisplay = view.Player.Skills.IsDefaultOrEmpty
            ? string.Empty
            : string.Join(
                Environment.NewLine,
                view.Player.Skills.Select(skill => string.Create(
                    CultureInfo.InvariantCulture,
                    $"{SkillIds.GetDisplayName(skill.Id)}: level {skill.Level} · {skill.Experience:0.0} XP")));
    }
}
