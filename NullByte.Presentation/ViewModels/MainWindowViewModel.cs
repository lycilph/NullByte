using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Contracts;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Terminal;
using System.Reactive.Disposables;

namespace NullByte.Presentation.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly IDispatcher dispatcher;
    private readonly CompositeDisposable subscriptions = [];

    public MainWindowViewModel(StartupViewModel startup, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(startup);
        ArgumentNullException.ThrowIfNull(dispatcher);
        Startup = startup;
        this.dispatcher = dispatcher;
    }

    public StartupViewModel Startup { get; }

    [ObservableProperty]
    public partial StatusBarViewModel? Status { get; set; }

    [ObservableProperty]
    public partial OperationsViewModel? Operations { get; set; }

    [ObservableProperty]
    public partial FocusedActivityViewModel? FocusedActivity { get; set; }

    [ObservableProperty]
    public partial TerminalViewModel? Terminal { get; set; }

    public void AttachGame(
        IGame game,
        ITerminal terminal,
        TerminalCommandCatalog catalog,
        ISaveGameService? saveService = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(catalog);

        if (Terminal is not null)
            throw new InvalidOperationException("A game is already attached.");

        Status = new StatusBarViewModel(game, dispatcher);
        subscriptions.Add(Status);
        Operations = new OperationsViewModel(game, dispatcher);
        subscriptions.Add(Operations);
        FocusedActivity = new FocusedActivityViewModel(game, dispatcher);
        FocusedActivity.BlockingChanged += OnFocusedActivityBlockingChanged;
        subscriptions.Add(FocusedActivity);
        Terminal = new TerminalViewModel(
            terminal,
            dispatcher,
            catalog,
            new TerminalCompletionContext(game, saveService))
        {
            IsBlocked = FocusedActivity.IsBlocking
        };
        subscriptions.Add(Terminal);
    }

    public void Dispose()
    {
        if (FocusedActivity is not null)
            FocusedActivity.BlockingChanged -= OnFocusedActivityBlockingChanged;
        subscriptions.Dispose();
    }

    private void OnFocusedActivityBlockingChanged(bool blocked)
    {
        if (Terminal is not null)
            Terminal.IsBlocked = blocked;
    }
}
