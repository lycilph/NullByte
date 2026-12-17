using NullByte.Core.Files;
using NullByte.Core.Scripting;
using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Restricts external integration actors to editor file operations and script-run requests.
/// All other actors retain the behavior of the wrapped policy.
/// </summary>
public sealed class IntegrationRestrictedActorPolicy : IActorPolicy
{
    private readonly IActorPolicy inner;

    public IntegrationRestrictedActorPolicy(IActorPolicy inner)
    {
        ArgumentNullException.ThrowIfNull(inner);
        this.inner = inner;
    }

    public ActorPolicyDecision Evaluate(Actor actor, ICommand command, GameState state)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);

        var decision = inner.Evaluate(actor, command, state);
        if (!decision.IsAllowed)
            return decision;

        if (command is IntegrationScriptRunCommand)
        {
            return actor.Kind == ActorKind.Integration
                ? ActorPolicyDecision.Allow()
                : ActorPolicyDecision.Reject(
                    "integration-command-forbidden",
                    "Only an external integration may submit an integration script-run request.");
        }

        if (actor.Kind != ActorKind.Integration)
            return decision;

        return command is EditorDirectoryCommand ||
            command is EditorFileCommand file && Enum.IsDefined(file.Operation) ||
            command is EditorFileSystemCommand fileSystem && Enum.IsDefined(fileSystem.Operation)
            ? ActorPolicyDecision.Allow()
            : ActorPolicyDecision.Reject(
                "integration-command-forbidden",
                "External integrations may only submit editor file operations and script-run requests.");
    }
}
