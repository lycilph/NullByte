using System.Collections.ObjectModel;
using System.Globalization;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Core.Terminal;
using NullByte.Presentation.Navigation;
using NullByte.Scripting;
using NullByte.ViewModels.Startup;

namespace NullByte.ViewModels.Workspace;

/// <summary>Presentation projection of runtime diagnostics and developer-only showcase controls.</summary>
public partial class DebugViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly IScriptHost scriptHost;
    private readonly ITerminalSession terminalSession;
    private readonly INavigationService navigation;
    private readonly CompositeDisposable subscriptions = new();
    private readonly Dispatcher dispatcher;
    private CancellationTokenSource? scriptCancellation;
    private int isDisposed;

    public DebugViewModel(IGame game, IScriptHost scriptHost, ITerminalSession terminalSession, INavigationService navigation)
        : this(new GameSession(game), scriptHost, terminalSession, navigation)
    {
    }

    public DebugViewModel(IGameSession session, IScriptHost scriptHost, ITerminalSession terminalSession, INavigationService navigation)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(scriptHost);
        ArgumentNullException.ThrowIfNull(terminalSession);
        ArgumentNullException.ThrowIfNull(navigation);

        this.session = session;
        this.scriptHost = scriptHost;
        this.terminalSession = terminalSession;
        this.navigation = navigation;
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
#if DEBUG
        IsPanelVisible = true;
#else
        IsPanelVisible = false;
#endif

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
    public partial bool IsScriptRunning { get; set; }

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

    public ObservableCollection<string> ActiveOperations { get; } = [];

    public string ScriptStatusDisplay => IsScriptRunning ? "Running" : "Idle";

    partial void OnIsScriptRunningChanged(bool value)
    {
        OnPropertyChanged(nameof(ScriptStatusDisplay));
        RunShowcaseScriptCommand.NotifyCanExecuteChanged();
        StopScriptCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void TogglePanel() => IsPanelVisible = !IsPanelVisible;

    [RelayCommand]
    private void ReplayStartup() => navigation.NavigateTo<StartupViewModel>();

    [RelayCommand(CanExecute = nameof(CanRunShowcaseScript))]
    private async Task RunShowcaseScriptAsync()
    {
        const string source = """
            var result = await nb.HackAsync();
            nb.Print($"Hack completed: {result.Succeeded}; {result.MoneyTransferred:N2} transferred.");
            """;

        using var cancellation = new CancellationTokenSource();
        scriptCancellation = cancellation;
        IsScriptRunning = true;

        try
        {
            await scriptHost.RunAsync(source, WriteScriptOutput, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            terminalSession.AppendOutput(new TerminalOutputEntry("Script stopped.", TerminalOutputKind.Script));
        }
        catch (ScriptCompilationException exception)
        {
            foreach (var diagnostic in exception.Diagnostics)
                terminalSession.AppendOutput(new TerminalOutputEntry(diagnostic, TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            terminalSession.AppendOutput(new TerminalOutputEntry($"Script failed: {exception.Message}", TerminalOutputKind.System));
        }
        finally
        {
            scriptCancellation = null;
            IsScriptRunning = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsScriptRunning))]
    private void StopScript() => scriptCancellation?.Cancel();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0)
            return;
        scriptCancellation?.Cancel();
        session.Changed -= OnSessionChanged;
        subscriptions.Dispose();
    }

    private bool CanRunShowcaseScript() => !IsScriptRunning;

    private void WriteScriptOutput(string message) =>
        terminalSession.AppendOutput(new TerminalOutputEntry(message, TerminalOutputKind.Script));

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
