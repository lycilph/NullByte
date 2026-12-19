namespace NullByte.Core.Contracts;

public enum ActorKind
{
    Ui,
    Terminal,
    Script,
    System,
    Integration
}

public readonly record struct Actor(ActorKind Kind, string Id = "")
{
    public static Actor Ui => new(ActorKind.Ui);

    public static Actor Terminal => new(ActorKind.Terminal);

    public static Actor Script(string id) => new(ActorKind.Script, id);

    public static Actor System => new(ActorKind.System);

    public static Actor Integration(string id) => new(ActorKind.Integration, id);
}
