using NullByte.Core.Terminal;

namespace NullByte.Tests.Infrastructure;

public static class TerminalSessionFactory
{
    public static TerminalSession Create() =>
        new(new TerminalCommandDispatcher());
}
