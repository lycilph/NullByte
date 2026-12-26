using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Operations;

internal sealed class OperationsUpdateHandler : IGameUpdateHandler
{
    public void Handle(IGameUpdateContext context) => OperationHandlers.Advance(context);
}
