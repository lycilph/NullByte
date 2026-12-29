using NullByte.Core.Contracts;
using NullByte.Presentation.Application.Composition;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Classic.ViewModels;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Startup;

namespace NullByte.Presentation.Interfaces.Classic.Composition;

public sealed class ClassicInterfaceComposition : IInterfacePresentation
{
    public ClassicInterfaceComposition(
        IGame game,
        TerminalViewModel terminal,
        ActivityPresenter activity,
        StartupViewModel startup,
        IDispatcher dispatcher)
    {
        Root = new ClassicShellViewModel(game, terminal, activity, startup, dispatcher);
    }

    public ClassicShellViewModel Root { get; }

    public InterfaceKind Kind => InterfaceKind.Classic;

    public object RootViewModel => Root;

    public Task WarmUpAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<bool> ConfirmShutdownAsync() => Task.FromResult(true);

    public void Dispose() => Root.Dispose();
}
