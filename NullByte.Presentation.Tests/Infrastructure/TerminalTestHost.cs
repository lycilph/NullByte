using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Runtime;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Terminal;
using NullByte.Scripting;
using System.Collections.Immutable;
using System.Reactive.Concurrency;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Shared.ViewModels;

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
    private readonly INewGameService? newGames;
    private readonly IDisposable? interfaceOwner;

    private TerminalTestHost(
        IGame game,
        FakeTimeProvider time,
        ScriptRuntime scriptRuntime,
        CommandTerminal terminal,
        IDisposable gameOwner,
        ISaveGameService? saves,
        IInterfaceSelection? interfaceSelection,
        IDisposable? interfaceOwner,
        INewGameService? newGames)
    {
        Game = game;
        Time = time;
        Scripts = scriptRuntime;
        this.terminal = terminal;
        this.gameOwner = gameOwner;
        this.saves = saves;
        Context = new TerminalCompletionContext(game, saves);
        InterfaceSelection = interfaceSelection;
        this.interfaceOwner = interfaceOwner;
        this.newGames = newGames;
    }

    public IGame Game { get; }

    public FakeTimeProvider Time { get; }

    public ScriptRuntime Scripts { get; }

    public CommandTerminal Terminal => terminal;

    public TerminalCommandCatalog Catalog => terminal.Catalog;

    public IInterfaceSelection? InterfaceSelection { get; }

    public TerminalCompletionContext Context { get; }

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
        bool useRules = false,
        GameMode? mode = null,
        IReadOnlyList<string>? initialUnlocks = null,
        INewGameService? newGames = null,
        Action<string>? editRequested = null)
    {
        _ = useRules;
        time ??= new FakeTimeProvider();
        if (setup is null)
        {
            var resolvedMode = mode ?? (connectUnlocked ? GameMode.Freeplay : GameMode.Tutorial);
            ImmutableArray<string> unlocks = initialUnlocks is not null
                ? [.. initialUnlocks]
                : resolvedMode == GameMode.Tutorial && !connectUnlocked
                    ? [.. TestSetup.Starter.Content.Unlocks
                        .Select(unlock => unlock.Id)
                        .Where(id => !string.Equals(id, UnlockIds.NetworkConnect, StringComparison.Ordinal))]
                    : [];
            setup = TestSetup.Starter with
            {
                RandomSeed = 0,
                Mode = resolvedMode,
                InitialUnlocks = unlocks
            };
        }
        else
        {
            setup = setup with { Mode = mode ?? GameMode.Freeplay };
            if (initialUnlocks is not null)
                setup = setup with { InitialUnlocks = [.. initialUnlocks] };
        }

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

        var scriptRuntime = new ScriptRuntime(game);
        var terminal = new CommandTerminal(
            game,
            scriptRuntime,
            saves,
            exitApplication,
            interfaceSelection,
            newGames,
            editRequested);
        return new TerminalTestHost(
            game,
            time,
            scriptRuntime,
            terminal,
            gameOwner,
            saves,
            interfaceSelection,
            interfaceOwner,
            newGames);
    }

    public TerminalViewModel CreateViewModel() =>
        new(Game, terminal, new ImmediateDispatcher(), terminal.Catalog, Context, newGames);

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
        Scripts.Dispose();
        gameOwner.Dispose();
    }
}
