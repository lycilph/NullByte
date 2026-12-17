using NullByte.Core.Files;
using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Restricts external integration actors to the editor file boundary. All other
/// actors retain the behavior of the wrapped policy.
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
        if (!decision.IsAllowed || actor.Kind != ActorKind.Integration)
            return decision;

        return command is NullByte.Core.Scripting.IntegrationScriptRunCommand ||\n            command is EditorDirectoryCommand || command is EditorFileCommand file && Enum.IsDefined(file.Operation) ||
            command is EditorFileSystemCommand fileSystem && Enum.IsDefined(fileSystem.Operation)
            ? ActorPolicyDecision.Allow()
            : ActorPolicyDecision.Reject(
                "integration-command-forbidden",
                "External integrations may only submit editor file operations.");
    }
}
