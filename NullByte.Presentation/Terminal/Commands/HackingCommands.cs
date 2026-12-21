using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class HackingCommands
{
    private readonly IGame game;

    public HackingCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "hack",
            "  hack [threads]       Start a timed hack against the current server",
            static () => true,
            HackAsync),
        new(
            "cancel",
            "  cancel [id]          Cancel one owned operation, or all when no id is given",
            static () => true,
            CancelAsync,
            [new TerminalArgumentCompletion(components.TerminalOperationIds)]),
        new(
            "ops",
            "  ops                  List active operations",
            static () => true,
            (_, _) => Task.FromResult(Ops()))
    ];

    public async Task<IReadOnlyList<TerminalEntry>> HackAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count > 2)
            return [TerminalFormat.Error("Usage: hack [threads]")];

        var threads = 1;
        if (arguments.Count == 2 &&
            !int.TryParse(arguments[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out threads))
        {
            return [TerminalFormat.Error("Threads must be an integer.")];
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Subscribe before dispatching so a completion or cancellation cannot be missed.
        var gate = new object();
        var bufferedEvents = new List<GameEvent>();
        long? operationId = null;
        var resolution = new TaskCompletionSource<GameEvent>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var subscription = game.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is not (HackCompleted or OperationCanceled))
                return;

            lock (gate)
            {
                if (operationId is null)
                    bufferedEvents.Add(gameEvent);
                else if (TerminalFormat.IsOperationEvent(gameEvent, operationId.Value))
                    resolution.TrySetResult(gameEvent);
            }
        });

        var result = await game.SendAsync(new HackCommand(threads), Actor.Terminal, cancellationToken);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Hack failed to start.")];

        var started = result.Value!;
        lock (gate)
        {
            operationId = started.OperationId;
            foreach (var gameEvent in bufferedEvents)
            {
                if (TerminalFormat.IsOperationEvent(gameEvent, started.OperationId))
                {
                    resolution.TrySetResult(gameEvent);
                    break;
                }
            }

            bufferedEvents.Clear();
        }

        var resolved = await resolution.Task.WaitAsync(cancellationToken);
        return resolved switch
        {
            HackCompleted completed => [TerminalFormat.HackCompletion(completed)],
            OperationCanceled canceled => [new($"Hack on {canceled.TargetHostname} canceled.", TerminalEntryKind.System)],
            _ => []
        };
    }

    public async Task<IReadOnlyList<TerminalEntry>> CancelAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
        {
            var result = await game.SendAsync(new CancelOwnedOperationsCommand(), Actor.Terminal, cancellationToken);
            return result.IsSuccess
                ? [new($"Canceled {result.Value} operation(s).", TerminalEntryKind.Output)]
                : [TerminalFormat.Error(result.Message ?? "Unable to cancel operations.")];
        }

        if (arguments.Count != 2)
            return [TerminalFormat.Error("Usage: cancel [id]")];
        if (!long.TryParse(arguments[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
            return [TerminalFormat.Error("Operation id must be an integer.")];

        var canceled = await game.SendAsync(new CancelOperationCommand(id), Actor.Terminal, cancellationToken);
        return canceled.IsSuccess
            ? [new($"Operation #{id} canceled.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(canceled.Message ?? "Unable to cancel operation.")];
    }

    public IReadOnlyList<TerminalEntry> Ops()
    {
        var operations = game.Current.Operations.Active;
        if (operations.IsDefaultOrEmpty)
            return [new("No active operations.", TerminalEntryKind.System)];

        return operations
            .Select(operation => new TerminalEntry(
                $"#{operation.Id} {operation.Type} {operation.TargetHostname} ({operation.Threads} thread(s), " +
                $"{operation.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)}s / " +
                $"{operation.Duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)}s, " +
                $"{(operation.Progress * 100).ToString("0", CultureInfo.InvariantCulture)}%)",
                TerminalEntryKind.Output))
            .ToArray();
    }
}
