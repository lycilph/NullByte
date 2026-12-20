using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Contracts;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Terminal;
using System.Reactive.Disposables;

namespace NullByte.Presentation.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly IUiDispatcher dispatcher;
    private readonly CompositeDisposable subscriptions = [];

    public MainWindowViewModel(StartupViewModel startup, IUiDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(startup);
        ArgumentNullException.ThrowIfNull(dispatcher);
        Startup = startup;
        this.dispatcher = dispatcher;
    }

    public StartupViewModel Startup { get; }

    [ObservableProperty]
    private StatusBarViewModel? status;

    [ObservableProperty]
    private OperationsViewModel? operations;

    [ObservableProperty]
    private TerminalViewModel? terminal;

    public void AttachGame(IGame game, ITerminal terminal)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminal);

        if (Terminal is not null)
            throw new InvalidOperationException("A game is already attached.");

        Status = new StatusBarViewModel(game, dispatcher);
        subscriptions.Add(Status);
        Operations = new OperationsViewModel(game, dispatcher);
        subscriptions.Add(Operations);
        Terminal = new TerminalViewModel(terminal, dispatcher);
        subscriptions.Add(Terminal);
    }

    public void Dispose() => subscriptions.Dispose();
}
