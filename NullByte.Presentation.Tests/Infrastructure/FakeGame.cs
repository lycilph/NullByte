using NullByte.Core.Contracts;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Reactive.Subjects;

namespace NullByte.Presentation.Tests.Infrastructure;

public sealed class FakeGame : IGame
{
    private readonly Subject<GameView> views = new();
    private readonly Subject<GameEvent> events = new();

    public FakeGame()
    {
        Current = CreateView();
    }

    public GameView Current { get; private set; }

    public IObservable<GameView> Views => views;

    public IObservable<GameEvent> Events => events;

    public GameClock Clock { get; set; } = GameClock.Start;

    public List<(object Command, Actor Actor)> SentCommands { get; } = [];

    public Func<object, Actor, Task<object?>>? SendHandler { get; set; }

    public Func<object, object?>? QueryHandler { get; set; }

    public Func<object, CancellationToken, Task<object?>>? AsyncQueryHandler { get; set; }

    public void Publish(GameView view, GameClock? clock = null)
    {
        Current = view;
        if (clock is not null)
            Clock = clock;
        views.OnNext(view);
    }

    public void Emit(GameEvent gameEvent) => events.OnNext(gameEvent);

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

    public async Task<TResult> QueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default)
    {
        if (AsyncQueryHandler is not null)
        {
            var result = await AsyncQueryHandler(query, cancellationToken);
            return (TResult)result!;
        }

        if (QueryHandler?.Invoke(query) is TResult syncResult)
            return syncResult;
        throw new NotSupportedException();
    }

    public static GameView CreateView(
        PlayerView? player = null,
        ImmutableArray<OperationView> operations = default,
        ImmutableArray<NarrativeEntryView> narrative = default,
        ImmutableArray<string> unlocked = default,
        ActivityView? activity = null,
        HardwareView? hardware = null,
        BotnetView? botnet = null,
        CloudServersView? cloudServers = null,
        int newDialogueEntryCount = 0) =>
        new(
            player ?? new PlayerView(0m, "home", "home", string.Empty, 1, 0d),
            new OperationsView(operations.IsDefault ? [] : operations),
            new UnlocksView(unlocked.IsDefault ? [] : unlocked),
            new NarrativeView(
                narrative.IsDefault ? [] : narrative,
                NewDialogueEntryCount: newDialogueEntryCount),
            activity,
            hardware ?? new HardwareView([], []),
            botnet,
            cloudServers);
}
