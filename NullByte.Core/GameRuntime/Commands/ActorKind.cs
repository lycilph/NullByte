namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Identifies the kind of consumer submitting a game command.
/// </summary>
public enum ActorKind
{
    Terminal,
    Ui,
    Script,
    System,
    Integration
}
