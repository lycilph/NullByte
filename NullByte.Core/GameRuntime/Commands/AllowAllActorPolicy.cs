using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Explicit policy for runtime stages that do not yet impose actor-specific restrictions.
/// </summary>
public sealed class AllowAllActorPolicy : IActorPolicy
{
    public static AllowAllActorPolicy Instance { get; } = new();

    private AllowAllActorPolicy()
    {
    }

    public ActorPolicyDecision Evaluate(Actor actor, ICommand command, GameState state) =>
        ActorPolicyDecision.Allow();
}
