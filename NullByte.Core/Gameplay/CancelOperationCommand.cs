using NullByte.Core.GameRuntime;

namespace NullByte.Core.Gameplay;

/// <summary>
/// Cancels one active operation owned by the initiating actor.
/// </summary>
public sealed record CancelOperationCommand(string OperationId) : ICommand<bool>;
