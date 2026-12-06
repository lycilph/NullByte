using NullByte.Core.GameRuntime;

namespace NullByte.Core.Gameplay;

/// <summary>
/// Cancels every active operation started by the initiating actor.
/// </summary>
public sealed record CancelOwnedOperationsCommand : ICommand<int>;
