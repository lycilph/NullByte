using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Activities;

internal sealed class ActivitiesUpdateHandler : IGameUpdateHandler
{
    public void Handle(IGameUpdateContext context) => ActivityHandlers.Advance(context);
}
