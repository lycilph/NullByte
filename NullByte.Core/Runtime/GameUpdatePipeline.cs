namespace NullByte.Core.Runtime;

internal sealed class GameUpdatePipeline(GameHandlerRegistry registry)
{
    private readonly IReadOnlyList<(int Order, IGameUpdateHandler Handler)> handlers =
        registry.Updates.ToArray();

    public void Execute(IGameContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (var (_, handler) in handlers)
            handler.Handle(context);
    }
}
