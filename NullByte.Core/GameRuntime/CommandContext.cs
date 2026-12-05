namespace NullByte.Core.GameRuntime;

/// <summary>
/// Authoritative metadata associated with an accepted command.
/// </summary>
public sealed record CommandContext
{
    public CommandContext(Actor actor)
    {
        if (!actor.IsValid)
            throw new ArgumentException("The actor identity is invalid.", nameof(actor));

        Actor = actor;
    }

    public Actor Actor { get; }
}
