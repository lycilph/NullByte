using System.Diagnostics;

namespace NullByte.Core.Terminal;

/// <summary>
/// A completion candidate. ReplacementText is inserted into the active token;
/// DisplayText and Description are presentation-only.
/// </summary>
[DebuggerDisplay("{DisplayText,nq} -> {ReplacementText,nq}")]
public sealed record CommandSuggestion(
    string DisplayText,
    string ReplacementText,
    string? Description = null);
