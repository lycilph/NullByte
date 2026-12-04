using NullByte.Core.Terminal;

namespace NullByte.Core.Tests.Infrastructure;

internal static class TerminalSessionFactory
{
    public static TerminalSession Create() =>
        new(new TerminalCommandDispatcher());
}
