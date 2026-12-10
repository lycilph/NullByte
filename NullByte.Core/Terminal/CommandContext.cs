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
    private readonly Action<string> requestEditor;

    public CommandContext(
        IGameSession session,
        Action<TerminalOutputEntry> publishOutput,
        Action<TerminalOperationProgress?> setActiveOperation,
        Action<string> requestEditor)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(publishOutput);
        ArgumentNullException.ThrowIfNull(setActiveOperation);
        ArgumentNullException.ThrowIfNull(requestEditor);

        this.session = session;
        this.publishOutput = publishOutput;
        this.setActiveOperation = setActiveOperation;
        this.requestEditor = requestEditor;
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

    public void RequestEditor(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        requestEditor(path);
    }
}
