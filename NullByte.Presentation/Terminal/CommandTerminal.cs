using NullByte.Core.Contracts;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Persistence;
using NullByte.Scripting;
using System.Reactive.Linq;

namespace NullByte.Presentation.Terminal;

/// <summary>
/// WPF-free parser/dispatcher mapping terminal text to typed Core commands and queries.
/// It reads only immutable views/queries and formats results and asynchronous gameplay events.
/// </summary>
public sealed class CommandTerminal : ITerminal, IDisposable
{
    private readonly TerminalCommandDispatcher dispatcher;
    private readonly ScriptRunner scriptRunner;

    public CommandTerminal(
        IGame game,
        ScriptHost scriptHost,
        ISaveGameService? saveService = null,
        Action? exitApplication = null,
        IInterfaceSelection? interfaceSelection = null,
        INewGameService? newGames = null)
        : this(
            game,
            new ScriptRunner(scriptHost ?? throw new ArgumentNullException(nameof(scriptHost))),
            saveService,
            exitApplication,
            interfaceSelection,
            newGames)
    {
    }

    public CommandTerminal(
        IGame game,
        ScriptRunner scriptRunner,
        ISaveGameService? saveService = null,
        Action? exitApplication = null,
        IInterfaceSelection? interfaceSelection = null,
        INewGameService? newGames = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scriptRunner);
        this.scriptRunner = scriptRunner;
        Catalog = TerminalCommandCatalog.Create(
            game,
            this.scriptRunner,
            saveService,
            exitApplication,
            interfaceSelection,
            newGames);
        dispatcher = new TerminalCommandDispatcher(Catalog);
        Notifications = game.Events
            .Select(TerminalFormat.Notification)
            .Where(entry => entry is not null)
            .Select(entry => entry!)
            .Merge(this.scriptRunner.Notifications);
    }

    public TerminalCommandCatalog Catalog { get; }

    public TerminalHistory History { get; } = new();

    public IObservable<TerminalEntry> Notifications { get; }

    public Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        string input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input))
            return Task.FromResult<IReadOnlyList<TerminalEntry>>([]);

        History.Record(input);

        if (!TerminalCommandParser.TryTokenize(input, out var arguments, out var error))
            return Task.FromResult<IReadOnlyList<TerminalEntry>>([TerminalFormat.Error(error!)]);

        if (arguments.Count == 0)
            return Task.FromResult<IReadOnlyList<TerminalEntry>>([]);

        return dispatcher.ExecuteAsync(arguments, cancellationToken);
    }

    public void Dispose() => scriptRunner.Dispose();
}
