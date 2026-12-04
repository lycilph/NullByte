namespace NullByte.Domain.Time;

public interface IGameClock
{
    DateTimeOffset UtcNow { get; }
}
