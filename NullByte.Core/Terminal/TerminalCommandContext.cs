using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Sessions;

namespace NullByte.Core.Terminal;

/// <summary>
/// Provides the application services and terminal notifications available to a command.
/// </summary>
public sealed class TerminalCommandContext
{
    public static Actor TerminalActor { get; } = new(ActorKind.Terminal, string.Empty);

    private readonly IGameSession session;
    private readonly Action<TerminalOutputEntry> publishOutput;
    private readonly Action<TerminalOperationProgress?> setActiveOperation;

    public TerminalCommandContext(
        IGameSession session,
        Action<TerminalOutputEntry> publishOutput,
        Action<TerminalOperationProgress?> setActiveOperation)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(publishOutput);
        ArgumentNullException.ThrowIfNull(setActiveOperation);

        this.session = session;
        this.publishOutput = publishOutput;
        this.setActiveOperation = setActiveOperation;
    }

    /// <summary>
    /// Gets the currently active game. Resolve this when executing rather than retaining
    /// a game instance across session replacement.
    /// </summary>
    public IGame Game => session.Current;

    public void PublishOutput(TerminalOutputEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        publishOutput(entry);
    }

    public void SetActiveOperation(TerminalOperationProgress? operation) =>
        setActiveOperation(operation);
}
