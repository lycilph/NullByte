namespace NullByte.Presentation.Terminal;

public interface ITerminal
{
    TerminalHistory History { get; }

    IObservable<TerminalEntry> Notifications { get; }

    Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(string input, CancellationToken cancellationToken = default);
}
