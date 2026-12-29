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
    public static readonly TimeSpan QuickSaveStatusDuration = TimeSpan.FromSeconds(3);

    private readonly IGame game;
    private readonly ISaveGameService? saves;
    private readonly IDispatcher dispatcher;
    private readonly Func<TimeSpan, CancellationToken, Task> delayAsync;
    private readonly ViewProjection projection;
    private readonly Dictionary<string, EnhancedSkillViewModel> skillsById;
    private CancellationTokenSource? quickSaveStatusCancellation;
    private bool disposed;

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
        ISaveGameService? saves = null,
        Func<TimeSpan, CancellationToken, Task>? delayAsync = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        this.saves = saves;
        this.dispatcher = dispatcher;
        this.delayAsync = delayAsync ?? Task.Delay;
        Activity = activity;
        Skills = SkillIds.All
            .Select(skillId => new EnhancedSkillViewModel(skillId))
            .ToArray();
        skillsById = Skills.ToDictionary(skill => skill.Id, StringComparer.Ordinal);
        projection = ViewProjection.Bind(game, dispatcher, static view => view, Apply);
    }

    public ActivityPresenter Activity { get; }

    public IReadOnlyList<EnhancedSkillViewModel> Skills { get; }

    public void Dispose()
    {
        disposed = true;
        CancelQuickSaveStatus();
        projection.Dispose();
    }

    private bool CanQuickSave() => !IsQuickSaving && saves is not null;

    [RelayCommand(CanExecute = nameof(CanQuickSave))]
    private async Task QuickSaveAsync()
    {
        if (saves is null || IsQuickSaving)
            return;

        IsQuickSaving = true;
        SetQuickSaveStatus(string.Empty);
        try
        {
            await saves.SaveAsync(game, SaveGameService.DefaultSlot);
            SetQuickSaveStatus("Quick saved.");
        }
        catch (Exception exception)
        {
            SetQuickSaveStatus($"Quick save failed: {exception.Message}");
        }
        finally
        {
            IsQuickSaving = false;
        }
    }

    private void SetQuickSaveStatus(string status)
    {
        CancelQuickSaveStatus();
        if (disposed)
            return;

        QuickSaveStatus = status;
        if (status.Length == 0)
            return;

        var cancellation = new CancellationTokenSource();
        quickSaveStatusCancellation = cancellation;
        _ = ClearQuickSaveStatusAsync(cancellation);
    }

    private async Task ClearQuickSaveStatusAsync(CancellationTokenSource cancellation)
    {
        try
        {
            await delayAsync(QuickSaveStatusDuration, cancellation.Token).ConfigureAwait(false);
            if (cancellation.IsCancellationRequested)
                return;

            dispatcher.Post(() =>
            {
                if (ReferenceEquals(quickSaveStatusCancellation, cancellation))
                    QuickSaveStatus = string.Empty;
            });
        }
        catch (Exception)
        {
            // Cancellation or disposal ends the pending status clear.
        }
    }

    private void CancelQuickSaveStatus()
    {
        var cancellation = quickSaveStatusCancellation;
        quickSaveStatusCancellation = null;
        if (cancellation is null)
            return;

        cancellation.Cancel();
        cancellation.Dispose();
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
