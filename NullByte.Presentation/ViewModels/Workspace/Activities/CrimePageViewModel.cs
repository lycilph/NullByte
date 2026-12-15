using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Presentation.ViewModels.Workspace.Activities;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;

namespace NullByte.ViewModels.Workspace;

/// <summary>Crime page: a risk/reward table ordered by expected income per second.</summary>
public sealed partial class CrimePageViewModel : ActivityPageViewModelBase
{
    public CrimePageViewModel(IGameSession session) : base(session)
    {
        CrimeView = CollectionViewSource.GetDefaultView(Crimes);
        CrimeView.SortDescriptions.Add(
            new SortDescription(nameof(CrimeItemViewModel.ExpectedMoneyPerSecond), ListSortDirection.Descending));
        if (CrimeView is ICollectionViewLiveShaping live)
        {
            live.IsLiveSorting = true;
            live.LiveSortingProperties.Add(nameof(CrimeItemViewModel.ExpectedMoneyPerSecond));
        }
    }

    public ObservableCollection<CrimeItemViewModel> Crimes { get; } = [];

    /// <summary>The crimes in display order; the order follows live changes in expected income.</summary>
    public ICollectionView CrimeView { get; }

    [ObservableProperty] public partial CrimeItemViewModel? SelectedCrime { get; set; }
    [ObservableProperty] public partial bool RepeatAttempts { get; set; } = true;

    internal void Apply(IReadOnlyList<CrimeOptionView> crimes)
    {
        CollectionSync.Update(
            Crimes,
            crimes,
            crime => crime.Id,
            item => item.Id,
            crime => new CrimeItemViewModel(crime),
            (item, crime) => item.Update(crime));
        if (SelectedCrime is null || !Crimes.Contains(SelectedCrime))
            SelectedCrime = CrimeView.Cast<CrimeItemViewModel>().FirstOrDefault();
    }

    protected override async Task LoadAsync(IGame game, IGameQueries queries)
    {
        var configuration = await queries.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false);
        await ApplyAsync(game, () => Apply(configuration.Crime));
    }

    [RelayCommand]
    private Task StartAsync()
    {
        if (SelectedCrime is not { } crime)
        {
            Status = "Choose a crime first.";
            return Task.CompletedTask;
        }

        return SubmitAsync(
            new StartActivityCommand(ActivityArea.Crime, crime.Id, Repeat: RepeatAttempts),
            "The crime could not be started.");
    }
}

public sealed partial class CrimeItemViewModel : ObservableObject
{
    public CrimeItemViewModel(CrimeOptionView view)
    {
        Id = view.Id;
        Name = view.Name;
        Update(view);
    }

    public string Id { get; }
    public string Name { get; }

    [ObservableProperty] public partial double DurationSeconds { get; set; }
    [ObservableProperty] public partial double MoneyOnSuccess { get; set; }
    [ObservableProperty] public partial double SuccessChance { get; set; }
    [ObservableProperty] public partial double ExpectedMoneyPerSecond { get; set; }
    [ObservableProperty] public partial string ExperienceText { get; set; } = "";

    /// <summary>"Low", "Medium" or "High"; the view maps it to a colour.</summary>
    [ObservableProperty] public partial string Risk { get; set; } = "";

    public void Update(CrimeOptionView view)
    {
        DurationSeconds = view.DurationSeconds;
        MoneyOnSuccess = view.MoneyOnSuccess;
        SuccessChance = view.SuccessChance;
        ExpectedMoneyPerSecond = view.DurationSeconds > 0
            ? view.SuccessChance * view.MoneyOnSuccess / view.DurationSeconds
            : 0;
        ExperienceText = ActivityText.Skills(view.ExperienceOnSuccess, "0.##") + " XP per success";
        Risk = view.SuccessChance >= 0.5 ? "Low" : view.SuccessChance >= 0.15 ? "Medium" : "High";
    }
}
