using NullByte.Core.GameRuntime;

namespace NullByte.Core.Terminal;

/// <summary>
/// Provides the application services and terminal notifications available to a command.
/// </summary>
public sealed class CommandContext
{
    public static Actor TerminalActor { get; } = new(ActorKind.Terminal, string.Empty);

    private readonly IGameSession session;
    private readonly Action<TerminalOutputEntry> publishOutput;
    private readonly Action<TerminalOperationProgress?> setActiveOperation;
    private readonly Func<IDisposable> beginAsyncOutput;

    public CommandContext(
        IGameSession session,
        Action<TerminalOutputEntry> publishOutput,
        Action<TerminalOperationProgress?> setActiveOperation,
        Func<IDisposable> beginAsyncOutput)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(publishOutput);
        ArgumentNullException.ThrowIfNull(setActiveOperation);
        ArgumentNullException.ThrowIfNull(beginAsyncOutput);

        this.session = session;
        this.publishOutput = publishOutput;
        this.setActiveOperation = setActiveOperation;
        this.beginAsyncOutput = beginAsyncOutput;
    }

    /// <summary>
    /// Gets the currently active game. Resolve this when executing rather than retaining
    /// a game instance across session replacement.
    /// </summary>
    public IGame Game => session.Current;

    public IGameQueries Queries => session.Queries;

    public void PublishOutput(TerminalOutputEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        publishOutput(entry);
    }

    public void SetActiveOperation(TerminalOperationProgress? operation) =>
        setActiveOperation(operation);

    /// <summary>Marks an asynchronous command-output sequence as active until disposed.</summary>
    public IDisposable BeginAsyncOutput() => beginAsyncOutput();

}
