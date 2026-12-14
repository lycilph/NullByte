using System.Diagnostics;

namespace NullByte.Core.Terminal;

/// <summary>
/// Describes a terminal command independently of its execution implementation.
/// </summary>
[DebuggerDisplay("{Name,nq} ({Usage,nq})")]
public sealed record CommandDescriptor(
    string Name,
    string Description,
    string Usage,
    IReadOnlyList<string>? Aliases = null,
    IReadOnlyList<CommandArgumentDescriptor>? Arguments = null,
    string? RequiredCapabilityId = null);
