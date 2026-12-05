namespace NullByte.Core.Terminal;

public interface ITerminalCommandDispatcher
{
    TerminalCommandResult Dispatch(string command);
}
