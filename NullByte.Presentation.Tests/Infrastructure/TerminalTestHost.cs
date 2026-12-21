using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.ViewModels;
using NullByte.Scripting;
using System.Reactive.Concurrency;

namespace NullByte.Presentation.Tests.Infrastructure;

internal sealed class TerminalTestHost : IDisposable
{
    private readonly CommandTerminal terminal;
    private readonly IDisposable gameOwner;
    private readonly ISaveGameService? saves;

    private TerminalTestHost(
        IGame game,
        FakeTimeProvider time,
        CommandTerminal terminal,
        IDisposable gameOwner,
        ISaveGameService? saves)
    {
        Game = game;
        Time = time;
        this.terminal = terminal;
        this.gameOwner = gameOwner;
        this.saves = saves;
    }

    public IGame Game { get; }

    public FakeTimeProvider Time { get; }

    public CommandTerminal Terminal => terminal;

    public TerminalCommandCatalog Catalog => terminal.Catalog;

    public TerminalCompletionContext Context => new(Game, saves);

    public static TerminalTestHost Create(
        FakeTimeProvider? time = null,
        bool connectUnlocked = true,
        bool useSession = false,
        ISaveGameService? saves = null,
        GameLoopOptions? loopOptions = null,
        Action? exitApplication = null,
        GameSetup? setup = null)
    {
        time ??= new FakeTimeProvider();
        setup ??= GameSetup.Starter with
        {
            RandomSeed = 0,
            InitialUnlocks = connectUnlocked ? [UnlockIds.RemoteConnect] : []
        };
        var runtime = new GameRuntime(
            setup,
            loopOptions ?? new GameLoopOptions
            {
                FixedStep = TimeSpan.FromHours(1),
                MaxStepsPerIteration = 1,
                MaxBatchSize = 32
            },
            time,
            TaskPoolScheduler.Default);

        IGame game = runtime;
        IDisposable gameOwner = runtime;
        if (useSession)
        {
            var session = new GameSession(runtime);
            game = session;
            gameOwner = session;
        }

        var scriptHost = new ScriptHost(game);
        var terminal = new CommandTerminal(game, scriptHost, saves, exitApplication);
        return new TerminalTestHost(game, time, terminal, gameOwner, saves);
    }

    public TerminalViewModel CreateViewModel() =>
        new(terminal, new ImmediateDispatcher(), terminal.Catalog, Context);

    public void Dispose()
    {
        terminal.Dispose();
        gameOwner.Dispose();
    }
}
