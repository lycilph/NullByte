using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Botnet;

internal sealed class BotnetUpdateHandler : IGameUpdateHandler
{
    public void Handle(IGameContext context) => BotnetHandlers.Advance(context);
}
