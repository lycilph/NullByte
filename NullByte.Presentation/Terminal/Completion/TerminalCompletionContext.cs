using NullByte.Core.Contracts;
using NullByte.Presentation.Persistence;

namespace NullByte.Presentation.Terminal;

public sealed record TerminalCompletionContext(IGame Game, ISaveGameService? Saves = null);
