namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// A typed request to change game state.
/// </summary>
public interface ICommand
{
}

/// <summary>
/// A command with a typed result.
/// </summary>
public interface ICommand<TResult> : ICommand
{
}
