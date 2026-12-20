using NullByte.Core.Contracts;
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
    private readonly ScriptRunner scripts;

    public CommandTerminal(IGame game, ScriptHost scripts)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scripts);
        this.scripts = new ScriptRunner(scripts);
        dispatcher = new TerminalCommandDispatcher(game, this.scripts);
        Notifications = game.Events
            .Select(TerminalFormat.Notification)
            .Where(entry => entry is not null)
            .Select(entry => entry!)
            .Merge(this.scripts.Notifications);
    }

    public IObservable<TerminalEntry> Notifications { get; }

    public Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        string input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input))
            return Task.FromResult<IReadOnlyList<TerminalEntry>>([]);

        if (!TerminalCommandParser.TryTokenize(input, out var arguments, out var error))
            return Task.FromResult<IReadOnlyList<TerminalEntry>>([TerminalFormat.Error(error!)]);

        if (arguments.Count == 0)
            return Task.FromResult<IReadOnlyList<TerminalEntry>>([]);

        return dispatcher.ExecuteAsync(arguments, cancellationToken);
    }

    public void Dispose() => scripts.Dispose();
}
