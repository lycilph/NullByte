using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Presentation.Navigation;
using NullByte.ViewModels.Startup;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Workspace;

/// <summary>Presentation projection of runtime diagnostics and developer-only controls.</summary>
public partial class DebugViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly INavigationService navigation;
    private readonly CompositeDisposable subscriptions = new();
    private readonly Dispatcher dispatcher;
    private int isDisposed;

    public DebugViewModel(IGame game, INavigationService navigation)
        : this(new GameSession(game), navigation)
    {
    }

    public DebugViewModel(IGameSession session, INavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(navigation);

        this.session = session;
        this.navigation = navigation;
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        var refreshTimer = Observable.Interval(TimeSpan.FromMilliseconds(250))
            .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
            .Subscribe(_ => Refresh());
        subscriptions.Add(refreshTimer);
        session.Changed += OnSessionChanged;
        Refresh();
    }

    [ObservableProperty]
    public partial bool IsPanelVisible { get; set; }

    [ObservableProperty]
    public partial string SimulationTimeDisplay { get; set; } = "00:00:00";

    [ObservableProperty]
    public partial long SimulationTick { get; set; }

    [ObservableProperty]
    public partial string ClockStateDisplay { get; set; } = GameClockState.Running.ToString();

    [ObservableProperty]
    public partial string SpeedMultiplierDisplay { get; set; } = "1.0x";

    [ObservableProperty]
    public partial int ActiveOperationCount { get; set; }

    [ObservableProperty]
    public partial string PlayerMoneyDisplay { get; set; } = "$0.00";

    [ObservableProperty]
    public partial string MoneyToAdd { get; set; } = "100000";

    [ObservableProperty]
    public partial string MoneyStatus { get; set; } = string.Empty;

    public ObservableCollection<string> ActiveOperations { get; } = [];

    partial void OnMoneyToAddChanged(string value) => AddMoneyCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    private void TogglePanel() => IsPanelVisible = !IsPanelVisible;

    [RelayCommand]
    private void ReplayStartup() => navigation.NavigateTo<StartupViewModel>();

    [RelayCommand(CanExecute = nameof(CanAddMoney))]
    private async Task AddMoneyAsync()
    {
        if (!TryParseMoneyAmount(MoneyToAdd, out var amount))
        {
            MoneyStatus = "Enter a positive amount.";
            return;
        }

        var game = session.Current;
        try
        {
            var result = await game.SubmitAsync(
                new AddPlayerMoneyCommand(amount),
                new Actor(ActorKind.Ui, string.Empty));
            if (!ReferenceEquals(game, session.Current))
            {
                MoneyStatus = "The active game changed before the money was added.";
                return;
            }

            MoneyStatus = result.IsSuccess
                ? $"Added ${result.Value!.AmountAdded:N2}. Balance: ${result.Value.PlayerMoney:N2}."
                : result.Message ?? "Adding money was rejected.";
            if (result.IsSuccess)
                Refresh();
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            MoneyStatus = exception.Message;
        }
    }

    private bool CanAddMoney() => TryParseMoneyAmount(MoneyToAdd, out _);

    private static bool TryParseMoneyAmount(string? text, out decimal amount)
    {
        amount = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        return decimal.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out amount) && amount > 0
            || decimal.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out amount) && amount > 0;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0)
            return;
        session.Changed -= OnSessionChanged;
        subscriptions.Dispose();
    }

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;

        if (dispatcher.CheckAccess())
            Refresh();
        else
            dispatcher.BeginInvoke(Refresh);
    }

    private void Refresh()
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;

        var game = session.Current;
        var view = game.Current;
        var clock = game.Clock;
        SimulationTimeDisplay = clock.SimulationTime.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
        SimulationTick = clock.SimulationTick;
        ClockStateDisplay = clock.State.ToString();
        SpeedMultiplierDisplay = $"{clock.SpeedMultiplier.ToString("0.##", CultureInfo.InvariantCulture)}x";
        ActiveOperationCount = view.Operations.Length;
        PlayerMoneyDisplay = $"${view.PlayerMoney.ToString("N2", CultureInfo.InvariantCulture)}";

        ActiveOperations.Clear();
        foreach (var operation in view.Operations)
        {
            ActiveOperations.Add(
                $"{operation.Type.ToUpperInvariant()} / {operation.Target}  " +
                $"{operation.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)}s / " +
                $"{operation.Duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)}s");
        }
    }
}
