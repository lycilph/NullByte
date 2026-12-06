namespace NullByte.Core.Terminal;

public interface ITerminalCommandDispatcher
{
    event Action<TerminalOutputEntry>? OutputProduced;

    TerminalCommandResult Dispatch(string command);
}
