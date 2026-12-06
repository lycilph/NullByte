using NullByte.Core.GameRuntime;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay;

/// <summary>
/// Starts a timed hack attempt against a server identified by hostname.
/// </summary>
public sealed record HackCommand(string Hostname) : ICommand<HackOutcome>;
