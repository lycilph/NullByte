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
    private readonly Dictionary<string, EnhancedSkillViewModel> skillsById;

    [ObservableProperty]
    public partial string MoneyDisplay { get; set; } = "$0.00";

    [ObservableProperty]
    public partial int ServerCount { get; set; }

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
        Skills = SkillIds.All
            .Select(skillId => new EnhancedSkillViewModel(skillId))
            .ToArray();
        skillsById = Skills.ToDictionary(skill => skill.Id, StringComparer.Ordinal);
        projection = ViewProjection.Bind(game, dispatcher, static view => view, Apply);
    }

    public ActivityPresenter Activity { get; }

    public IReadOnlyList<EnhancedSkillViewModel> Skills { get; }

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
        if (view.Player.Skills.IsDefaultOrEmpty)
            return;

        foreach (var skill in view.Player.Skills)
        {
            if (skillsById.TryGetValue(skill.Id, out var item))
                item.Update(skill);
        }
    }
}
