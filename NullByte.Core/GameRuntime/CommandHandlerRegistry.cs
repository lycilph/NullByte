using NullByte.Domain;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Holds the command handlers used by one game instance.
/// Register handlers before constructing the game.
/// </summary>
public sealed class CommandHandlerRegistry
{
    private readonly Dictionary<Type, ICommandHandlerInvoker> handlers = [];
    private bool isSealed;

    public void Register<TCommand, TResult>(ICommandHandler<TCommand, TResult> handler)
        where TCommand : ICommand<TResult>
    {
        ArgumentNullException.ThrowIfNull(handler);

        if (isSealed)
            throw new InvalidOperationException("The handler registry is already in use.");

        if (!handlers.TryAdd(typeof(TCommand), new CommandHandlerInvoker<TCommand, TResult>(handler)))
            throw new InvalidOperationException($"A handler for '{typeof(TCommand).Name}' is already registered.");
    }

    internal CommandResult<TResult> Handle<TResult>(
        ICommand<TResult> command,
        GameState state,
        CommandContext context)
    {
        if (!handlers.TryGetValue(command.GetType(), out var invoker))
            return CommandResult<TResult>.Failed(
                "handler-not-registered",
                $"No handler is registered for command '{command.GetType().Name}'.");

        return ((ICommandHandlerInvoker<TResult>)invoker).Handle(command, state, context);
    }

    internal void Seal() => isSealed = true;

    private interface ICommandHandlerInvoker<TResult>
    {
        CommandResult<TResult> Handle(ICommand<TResult> command, GameState state, CommandContext context);
    }

    private sealed class CommandHandlerInvoker<TCommand, TResult>(
        ICommandHandler<TCommand, TResult> handler) : ICommandHandlerInvoker<TResult>
        where TCommand : ICommand<TResult>
    {
        public CommandResult<TResult> Handle(
            ICommand<TResult> command,
            GameState state,
            CommandContext context) =>
            handler.Handle((TCommand)command, state, context);
    }
}
