namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Identifies who initiated a command.
/// </summary>
public readonly record struct Actor
{
    public Actor(ActorKind kind, string id)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));

        ArgumentNullException.ThrowIfNull(id);

        if ((kind is ActorKind.Script or ActorKind.System or ActorKind.Integration) && string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Script, system and integration actors require a stable ID.", nameof(id));

        if ((kind is ActorKind.Terminal or ActorKind.Ui) && !string.IsNullOrEmpty(id))
            throw new ArgumentException("Terminal and UI actors do not use an instance ID.", nameof(id));

        Kind = kind;
        Id = id;
    }

    public ActorKind Kind { get; }

    public string Id { get; }

    internal bool IsValid =>
        Enum.IsDefined(Kind)
        && Id is not null
        && (Kind is ActorKind.Terminal or ActorKind.Ui
            ? Id.Length == 0
            : !string.IsNullOrWhiteSpace(Id));
}
