using NullByte.Core.Files;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Progression;
using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Actor policy for production games: allows everything except a small
/// deny-list for script actors. Scripts may not submit the debug money
/// command, Dark Web/augmentation purchases, faction join/work/invitation
/// evaluation, or the connected-server terminal/editor file commands
/// (scripts use the targeted server file command instead). All other
/// actors (terminal, UI, system) are unaffected.
/// </summary>
public sealed class ScriptRestrictedActorPolicy : IActorPolicy
{
    public static ScriptRestrictedActorPolicy Instance { get; } = new();

    public ActorPolicyDecision Evaluate(Actor actor, ICommand command, GameState state)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);

        if (actor.Kind != ActorKind.Script)
            return ActorPolicyDecision.Allow();

        return command switch
        {
            AddPlayerMoneyCommand or
            PurchaseProgramCommand or
            PurchaseAugmentationCommand or
            JoinFactionCommand or
            StartFactionWorkCommand or
            EvaluateFactionInvitationsCommand or
            FileOperationCommand or
            EditorFileCommand =>
                ActorPolicyDecision.Reject(
                    "script-command-forbidden",
                    "Scripts cannot submit this command. It is reserved for the terminal or UI."),
            _ => ActorPolicyDecision.Allow(),
        };
    }
}
