using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Runtime;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.ViewModels;
using NullByte.Scripting;
using System.Reactive.Concurrency;

namespace NullByte.Presentation.Tests.Infrastructure;

internal sealed class TerminalTestHost : IDisposable
{
    public static GameLoopOptions StepOptions { get; } = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 32,
        MaxBatchSize = 32
    };

    private readonly CommandTerminal terminal;
    private readonly IDisposable gameOwner;
    private readonly ISaveGameService? saves;
    private readonly IDisposable? interfaceOwner;
    private readonly IDisposable? ruleOwner;

    private TerminalTestHost(
        IGame game,
        FakeTimeProvider time,
        CommandTerminal terminal,
        IDisposable gameOwner,
        ISaveGameService? saves,
        IInterfaceSelection? interfaceSelection,
        IDisposable? interfaceOwner,
        IDisposable? ruleOwner)
    {
        Game = game;
        Time = time;
        this.terminal = terminal;
        this.gameOwner = gameOwner;
        this.saves = saves;
        InterfaceSelection = interfaceSelection;
        this.interfaceOwner = interfaceOwner;
        this.ruleOwner = ruleOwner;
    }

    public IGame Game { get; }

    public FakeTimeProvider Time { get; }

    public CommandTerminal Terminal => terminal;

    public TerminalCommandCatalog Catalog => terminal.Catalog;

    public IInterfaceSelection? InterfaceSelection { get; }

    public TerminalCompletionContext Context => new(Game, saves);

    public static TerminalTestHost Create(
        FakeTimeProvider? time = null,
        bool connectUnlocked = true,
        bool useSession = false,
        ISaveGameService? saves = null,
        GameLoopOptions? loopOptions = null,
        Action? exitApplication = null,
        GameSetup? setup = null,
        IInterfaceSelection? interfaceSelection = null,
        ISettingsService? settings = null,
        bool useRules = false)
    {
        time ??= new FakeTimeProvider();
        setup ??= TestSetup.Starter with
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

        IDisposable? interfaceOwner = null;
        if (interfaceSelection is null && settings is not null)
        {
            var created = new InterfaceSelectionService(game, settings, new ImmediateDispatcher());
            interfaceSelection = created;
            interfaceOwner = created;
        }

        IDisposable? ruleOwner = useRules ? new EventRuleService(game) : null;
        var scriptHost = new ScriptHost(game);
        var terminal = new CommandTerminal(game, scriptHost, saves, exitApplication, interfaceSelection);
        return new TerminalTestHost(
            game,
            time,
            terminal,
            gameOwner,
            saves,
            interfaceSelection,
            interfaceOwner,
            ruleOwner);
    }

    public TerminalViewModel CreateViewModel() =>
        new(terminal, new ImmediateDispatcher(), terminal.Catalog, Context);

    public async Task<IReadOnlyList<string>> CandidatesAsync(
        string command,
        int argumentIndex = 0,
        string token = "",
        params string[] preceding)
    {
        var descriptor = Catalog.FindAvailable(command);
        Assert.NotNull(descriptor);
        return await descriptor.GetArgumentCandidatesAsync(
            Context,
            preceding,
            argumentIndex,
            token,
            TestContext.Current.CancellationToken);
    }

    public void Dispose()
    {
        interfaceOwner?.Dispose();
        terminal.Dispose();
        ruleOwner?.Dispose();
        gameOwner.Dispose();
    }
}
