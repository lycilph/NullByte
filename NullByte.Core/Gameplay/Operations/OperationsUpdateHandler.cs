using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Operations;

internal sealed class OperationsUpdateHandler : IGameUpdateHandler
{
    public void Handle(IGameContext context) => OperationHandlers.Advance(context);
}
