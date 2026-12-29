using NullByte.Core.Contracts;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Startup;

namespace NullByte.Presentation.Interfaces.Classic.ViewModels;

public sealed class ClassicShellViewModel : IDisposable
{
    public ClassicShellViewModel(
        IGame game,
        TerminalViewModel terminal,
        ActivityPresenter activity,
        StartupViewModel startup,
        IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(startup);
        ArgumentNullException.ThrowIfNull(dispatcher);

        Status = new StatusBarViewModel(game, dispatcher);
        Operations = new OperationsViewModel(game, dispatcher);
        Terminal = terminal;
        Activity = activity;
        Startup = startup;
    }

    public StatusBarViewModel Status { get; }

    public OperationsViewModel Operations { get; }

    public TerminalViewModel Terminal { get; }

    public ActivityPresenter Activity { get; }

    public StartupViewModel Startup { get; }

    public void Dispose()
    {
        Status.Dispose();
        Operations.Dispose();
    }
}
