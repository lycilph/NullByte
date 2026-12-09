using NullByte.Core.GameRuntime.Queries;

namespace NullByte.Core.Terminal;

/// <summary>Command-specific completion input. Arguments excludes the active argument.</summary>
public sealed record CompletionContext(
    IReadOnlyList<string> Arguments,
    string CurrentArgument,
    int ArgumentIndex,
    IGameQueries Queries,
    char? QuoteCharacter,
    CancellationToken CancellationToken = default);
