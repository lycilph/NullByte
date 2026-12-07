using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Evaluates whether an actor may submit a command against the authoritative game state.
/// Implementations must be deterministic and side-effect-free; evaluation runs on the game owner thread.
/// </summary>
public interface IActorPolicy
{
    ActorPolicyDecision Evaluate(Actor actor, ICommand command, GameState state);
}
