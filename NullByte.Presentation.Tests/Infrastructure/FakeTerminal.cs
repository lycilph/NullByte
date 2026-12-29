using NullByte.Presentation.Terminal;
using System.Reactive.Subjects;

namespace NullByte.Presentation.Tests.Infrastructure;

public sealed class FakeTerminal : ITerminal
{
    private readonly Subject<TerminalEntry> notifications = new();
    private readonly List<string> executedInputs = [];

    public TerminalHistory History { get; } = new();

    public IObservable<TerminalEntry> Notifications => notifications;

    public event Action? ClearRequested;

    public IReadOnlyList<string> ExecutedInputs => executedInputs;

    public Func<string, CancellationToken, Task<IReadOnlyList<TerminalEntry>>> ExecuteHandler { get; set; } =
        (_, _) => Task.FromResult<IReadOnlyList<TerminalEntry>>([]);

    public Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        string input,
        CancellationToken cancellationToken = default)
    {
        executedInputs.Add(input);
        History.Record(input);
        return ExecuteHandler(input, cancellationToken);
    }

    public void PublishNotification(TerminalEntry entry) => notifications.OnNext(entry);

    public void RequestClear() => ClearRequested?.Invoke();
}
