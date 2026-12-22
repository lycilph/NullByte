using NullByte.Core.Contracts;
using NullByte.Core.Views;
using System.Reactive.Linq;
using System.Reactive.Subjects;

namespace NullByte.Core.Tests.Infrastructure;

internal sealed class FakeGame : IGame
{
    private readonly Subject<GameEvent> events = new();

    public GameView Current { get; } = new(
        new PlayerView(0m, "home", "home", string.Empty, 1, 0d),
        new OperationsView([]),
        new ProgressionView([]),
        new NarrativeView([]));

    public IObservable<GameView> Views => Observable.Empty<GameView>();

    public IObservable<GameEvent> Events => events;

    public GameClock Clock => GameClock.Start;

    public List<(object Command, Actor Actor)> SentCommands { get; } = [];

    public Func<object, Actor, Task<object?>>? SendHandler { get; set; }

    public void Publish(GameEvent gameEvent) => events.OnNext(gameEvent);

    public async Task<CommandResult<TResult>> SendAsync<TResult>(
        ICommand<TResult> command,
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        SentCommands.Add((command, actor));
        if (SendHandler is null)
            throw new NotSupportedException();
        var result = await SendHandler(command, actor);
        return (CommandResult<TResult>)result!;
    }

    public Task<TResult> QueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
