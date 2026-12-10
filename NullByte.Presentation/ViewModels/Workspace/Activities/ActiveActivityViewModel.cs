using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.GameRuntime.Views;

namespace NullByte.ViewModels.Workspace;

/// <summary>The workspace-wide activity bar: the running (or last finished) activity with mode and stop controls.</summary>
public sealed partial class ActiveActivityViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly Dispatcher dispatcher;
    private IDisposable? subscription;
    private (string Kind, string DefinitionId, string Lifecycle)? signature;
    private int disposed;

    public ActiveActivityViewModel(IGameSession session)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        session.Changed += OnSessionChanged;
        Bind(session.Current);
    }

    [ObservableProperty] public partial bool IsVisible { get; set; }
    [ObservableProperty] public partial bool IsRunning { get; set; }
    [ObservableProperty] public partial bool IsFocused { get; set; }
    [ObservableProperty] public partial bool IsBackground { get; set; }
    [ObservableProperty] public partial bool ShowProgressBar { get; set; }
    [ObservableProperty] public partial double ProgressValue { get; set; }
    [ObservableProperty] public partial string Heading { get; set; } = "";
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Details { get; set; } = "";
    [ObservableProperty] public partial string Status { get; set; } = "";

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        session.Changed -= OnSessionChanged;
        subscription?.Dispose();
        subscription = null;
    }

    [RelayCommand]
    private Task StopAsync() => SubmitAsync(new StopActivityCommand());

    [RelayCommand]
    private Task SetModeAsync(string? mode)
    {
        var parsed = string.Equals(mode, "Background", StringComparison.OrdinalIgnoreCase)
            ? ActivityAttentionMode.Background
            : ActivityAttentionMode.Focused;
        return SubmitAsync(new SetActivityModeCommand(parsed));
    }

    internal void Apply(GameDynamicView view)
    {
        if (view.Activity is not { } activity)
        {
            IsVisible = false;
            signature = null;
            return;
        }

        IsVisible = true;
        IsRunning = activity.Lifecycle == "Active";
        IsFocused = activity.Mode == "Focused";
        IsBackground = activity.Mode == "Background";
        Heading = $"{activity.Lifecycle.ToUpperInvariant()} · {activity.Kind.ToUpperInvariant()}";
        ShowProgressBar = activity.Kind == "Crime";
        ProgressValue = activity.Progress;
        Details = activity.Kind == "Crime"
            ? $"{activity.Progress:P0} of this attempt · chance {(activity.CrimeChance ?? 0):P0} · {activity.Successes}/{activity.Attempts} succeeded · ${activity.MoneyEarned:N2} earned"
            : $"{activity.Elapsed:hh\\:mm\\:ss} elapsed · ${activity.MoneyEarned:N2} net · {activity.ExperienceEarned:N2} XP";

        var current = (activity.Kind, activity.DefinitionId, activity.Lifecycle);
        if (signature == current) return;
        signature = current;
        Name = activity.DefinitionId;
        _ = LoadNameAsync(session.Current);
    }

    private async Task LoadNameAsync(IGame game)
    {
        try
        {
            var state = await session.Queries.QueryAsync(new GetActivityStateQuery()).ConfigureAwait(false);
            await dispatcher.InvokeAsync(() =>
            {
                if (Volatile.Read(ref disposed) == 0 && ReferenceEquals(game, session.Current))
                    Name = state.DisplayName;
            });
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Could not load the activity name: {0}", exception);
        }
    }

    private async Task SubmitAsync(ICommand<string> command)
    {
        var game = session.Current;
        try
        {
            var result = await game.SubmitAsync(command, new Actor(ActorKind.Ui, string.Empty));
            if (!ReferenceEquals(game, session.Current)) return;
            Status = result.IsSuccess ? "" : result.Message ?? "The request was rejected.";
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            Status = exception.Message;
        }
    }

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0) return;
        if (dispatcher.CheckAccess()) Bind(game);
        else _ = dispatcher.BeginInvoke(() => Bind(game));
    }

    private void Bind(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current)) return;

        subscription?.Dispose();
        signature = null;
        subscription = game.Views
            .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
            .Subscribe(Apply, error => System.Diagnostics.Trace.TraceError("Activity bar view stream failed: {0}", error));
        Apply(game.Current);
    }
}
