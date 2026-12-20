namespace NullByte.Presentation.Infrastructure;

public interface IDispatcher
{
    void Post(Action action);
}
