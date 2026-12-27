namespace NullByte.Core.Runtime;

internal interface IGameUpdateHandler
{
    void Handle(IGameContext context);
}
