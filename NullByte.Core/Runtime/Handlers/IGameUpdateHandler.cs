namespace NullByte.Core.Runtime;

internal interface IGameUpdateHandler
{
    void Handle(IGameUpdateContext context);
}
