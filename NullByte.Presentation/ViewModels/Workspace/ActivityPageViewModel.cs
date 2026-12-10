using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.GameRuntime;
namespace NullByte.ViewModels.Workspace;

/// <summary>Shared activity workspace. Its live activity status is shown on every activity area.</summary>
public sealed partial class ActivityPageViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly Dispatcher dispatcher;
    private IDisposable? subscription;
    private ActivityConfigurationView? configuration;
    private int disposed;

    public ActivityPageViewModel(IGameSession session)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        session.Changed += OnGameChanged;
        BindGame(session.Current);
    }

    [ObservableProperty] public partial string Area { get; set; } = "Work";
    [ObservableProperty] public partial string Status { get; set; } = "Activities ready.";
    [ObservableProperty] public partial string CurrentActivity { get; set; } = "No active activity";
    [ObservableProperty] public partial string Progress { get; set; } = "";
    [ObservableProperty] public partial decimal PlayerMoney { get; set; }
    [ObservableProperty] public partial ActivityOptionView? SelectedOption { get; set; }
    [ObservableProperty] public partial ActivityOptionView? SelectedFacility { get; set; }
    partial void OnSelectedFacilityChanged(ActivityOptionView? value) => RefreshCourseOptions();
    [ObservableProperty] public partial bool RepeatCrime { get; set; } = true;
    public ObservableCollection<ActivityOptionView> Options { get; } = [];
    public ObservableCollection<ActivityOptionView> Facilities { get; } = [];

    public void SelectArea(string area)
    {
        if (area is not ("Work" or "Study" or "Training" or "Crime")) return;
        Area = area;
        RefreshOptions();
        _ = LoadConfigurationAsync(session.Current);
    }

    [RelayCommand]
    private async Task StartAsync()
    {
        if (SelectedOption is null) { Status = "Choose an available option first."; return; }
        var kind = Enum.Parse<ActivityArea>(Area);
        var game = session.Current;
        await SubmitAsync(game, new StartActivityCommand(kind, SelectedOption.Id,
            kind is ActivityArea.Study or ActivityArea.Training ? SelectedFacility?.Id : null,
            kind == ActivityArea.Work ? SelectedOption.CareerId : null, ActivityAttentionMode.Focused, RepeatCrime), "The activity could not be started.");
    }

    [RelayCommand]
    private async Task StopAsync()
    {
        await SubmitAsync(session.Current, new StopActivityCommand(), "The activity could not be stopped.");
    }

    [RelayCommand]
    private async Task SetModeAsync(string mode)
    {
        var selected = Enum.Parse<ActivityAttentionMode>(mode);
        await SubmitAsync(session.Current, new SetActivityModeCommand(selected), "The activity mode could not be changed.");
    }

    private async Task SubmitAsync(IGame game, ICommand<string> command, string fallbackMessage)
    {
        try
        {
            var result = await game.SubmitAsync(command, new Actor(ActorKind.Ui, string.Empty));
            if (!ReferenceEquals(game, session.Current))
            {
                Status = "The active game changed before the activity request completed.";
                return;
            }
            Status = result.IsSuccess ? result.Value! : result.Message ?? fallbackMessage;
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            Status = exception.Message;
        }
    }

    private void OnGameChanged(NullByte.Core.GameRuntime.IGame game)
    {
        if (dispatcher.CheckAccess()) BindGame(game);
        else _ = dispatcher.BeginInvoke(() => BindGame(game));
    }

    private void BindGame(NullByte.Core.GameRuntime.IGame game)
    {
        if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current)) return;
        subscription?.Dispose();
        subscription = game.Views.ObserveOn(new DispatcherSynchronizationContext(dispatcher)).Subscribe(_ => RefreshView(), error => System.Diagnostics.Trace.TraceError("Activity view stream failed: {0}", error));
        RefreshView();
        _ = LoadConfigurationAsync(game);
    }

    private async Task LoadConfigurationAsync(NullByte.Core.GameRuntime.IGame game)
    {
        try
        {
            var result = await session.Queries.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false);
            if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current)) return;
            await dispatcher.InvokeAsync(() => { if (ReferenceEquals(game, session.Current)) { configuration = result; RefreshOptions(); } });
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            await dispatcher.InvokeAsync(() =>
            {
                if (Volatile.Read(ref disposed) == 0 && ReferenceEquals(game, session.Current))
                    Status = exception.Message;
            });
        }
    }

    private void RefreshView()
    {
        if (Volatile.Read(ref disposed) != 0) return;
        var view = session.Current.Current;
        PlayerMoney = view.PlayerMoney;
        var activity = view.Activity;
        CurrentActivity = activity is null ? "No activity history" : $"{activity.Lifecycle}: {activity.Kind} — {activity.DefinitionId} ({activity.Mode})";
        Progress = activity is null ? "" : activity.Kind == "Crime" ? $"Attempt progress {activity.Progress:P0} · chance {activity.CrimeChance:P1} · {activity.Successes}/{activity.Attempts} successes" : $"{activity.Elapsed:g} elapsed · ${activity.MoneyEarned:N2} net · {activity.ExperienceEarned:N2} XP";
    }

    private void RefreshOptions()
    {
        var values = Area switch { "Work" => configuration?.Work ?? [], "Study" => configuration?.Study ?? [], "Training" => configuration?.Training ?? [], _ => configuration?.Crime ?? [] };
        Options.Clear(); Facilities.Clear();
        foreach (var option in values)
            if (option.Kind == "Facility") Facilities.Add(option); else Options.Add(option);
        SelectedFacility = Facilities.FirstOrDefault();
        RefreshCourseOptions();
    }

    private void RefreshCourseOptions()
    {
        if (Area is not ("Study" or "Training")) return;
        var facilityId = SelectedFacility?.Id;
        var available = (configuration?.Study ?? []).Concat(configuration?.Training ?? [])
            .Where(option => option.Kind != "Facility" &&
                (option.AllowedFacilityIds.IsDefaultOrEmpty || (facilityId is not null && option.AllowedFacilityIds.Contains(facilityId, StringComparer.OrdinalIgnoreCase))) &&
                option.Kind == Area);
        var selectedId = SelectedOption?.Id;
        Options.Clear();
        foreach (var option in available) Options.Add(option);
        SelectedOption = Options.FirstOrDefault(option => option.Id == selectedId) ?? Options.FirstOrDefault();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        session.Changed -= OnGameChanged; subscription?.Dispose(); subscription = null;
    }
}
