namespace NullByte.Presentation.Shared.Infrastructure;

public interface IDispatcher
{
    void Post(Action action);
}
