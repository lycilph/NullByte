namespace NullByte.Core.GameRuntime;

/// <summary>
/// Identifies the kind of consumer submitting a game command.
/// </summary>
public enum ActorKind
{
    Terminal,
    Ui,
    Script,
    System
}
