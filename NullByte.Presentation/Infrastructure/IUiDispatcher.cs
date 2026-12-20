namespace NullByte.Presentation.Infrastructure;

public interface IUiDispatcher
{
    void Post(Action action);
}
