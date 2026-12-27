using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Operations;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class HackingCommands
{
    private readonly IGame game;
    private readonly OperationWaiter operationWaiter;

    public HackingCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
        operationWaiter = new OperationWaiter(game);
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "hack",
            "  hack [threads]       Start a timed hack against the current server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ServerOperations),
            HackAsync),
        new(
            "grow",
            "  grow [threads]       Start a timed grow against the current server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ServerOperations),
            GrowAsync),
        new(
            "weaken",
            "  weaken [threads]     Start a timed weaken against the current server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ServerOperations),
            WeakenAsync),
        new(
            "backdoor",
            "  backdoor             Install a timed backdoor on the current server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ServerBackdoor),
            BackdoorAsync),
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

    public Task<IReadOnlyList<TerminalEntry>> HackAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        RunTimedAsync<HackResult>(
            arguments,
            "Usage: hack [threads]",
            threads => new HackCommand(threads),
            cancellationToken,
            outcome => outcome switch
            {
                OperationWaitOutcome<HackResult>.Rejected rejected =>
                    [TerminalFormat.Error(rejected.Message ?? "Hack failed to start.")],
                OperationWaitOutcome<HackResult>.Completed completed =>
                    [TerminalFormat.HackCompletion((HackCompleted)completed.Event)],
                OperationWaitOutcome<HackResult>.Canceled canceled =>
                    [TerminalFormat.OperationCanceled(canceled.Event)],
                _ => []
            });

    public Task<IReadOnlyList<TerminalEntry>> GrowAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        RunTimedAsync<GrowResult>(
            arguments,
            "Usage: grow [threads]",
            threads => new GrowCommand(threads),
            cancellationToken,
            outcome => outcome switch
            {
                OperationWaitOutcome<GrowResult>.Rejected rejected =>
                    [TerminalFormat.Error(rejected.Message ?? "Grow failed to start.")],
                OperationWaitOutcome<GrowResult>.Completed completed =>
                    [TerminalFormat.GrowCompletion((GrowCompleted)completed.Event)],
                OperationWaitOutcome<GrowResult>.Canceled canceled =>
                    [TerminalFormat.OperationCanceled(canceled.Event)],
                _ => []
            });

    public Task<IReadOnlyList<TerminalEntry>> WeakenAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        RunTimedAsync<WeakenResult>(
            arguments,
            "Usage: weaken [threads]",
            threads => new WeakenCommand(threads),
            cancellationToken,
            outcome => outcome switch
            {
                OperationWaitOutcome<WeakenResult>.Rejected rejected =>
                    [TerminalFormat.Error(rejected.Message ?? "Weaken failed to start.")],
                OperationWaitOutcome<WeakenResult>.Completed completed =>
                    [TerminalFormat.WeakenCompletion((WeakenCompleted)completed.Event)],
                OperationWaitOutcome<WeakenResult>.Canceled canceled =>
                    [TerminalFormat.OperationCanceled(canceled.Event)],
                _ => []
            });

    public async Task<IReadOnlyList<TerminalEntry>> BackdoorAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: backdoor")];

        cancellationToken.ThrowIfCancellationRequested();
        var outcome = await operationWaiter
            .WaitAsync(Actor.Terminal, new BackdoorCommand(), cancellationToken)
            .ConfigureAwait(false);
        return outcome switch
        {
            OperationWaitOutcome<BackdoorResult>.Rejected rejected =>
                [TerminalFormat.Error(rejected.Message ?? "Backdoor failed to start.")],
            OperationWaitOutcome<BackdoorResult>.Completed completed =>
                [TerminalFormat.BackdoorCompletion((BackdoorCompleted)completed.Event)],
            OperationWaitOutcome<BackdoorResult>.Canceled canceled =>
                [TerminalFormat.OperationCanceled(canceled.Event)],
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

    private async Task<IReadOnlyList<TerminalEntry>> RunTimedAsync<TStarted>(
        IReadOnlyList<string> arguments,
        string usage,
        Func<int, ICommand<TStarted>> createCommand,
        CancellationToken cancellationToken,
        Func<OperationWaitOutcome<TStarted>, IReadOnlyList<TerminalEntry>> map)
        where TStarted : IOperationStart
    {
        if (!TryParseThreads(arguments, usage, out var threads, out var error))
            return error!;

        cancellationToken.ThrowIfCancellationRequested();
        var outcome = await operationWaiter
            .WaitAsync(Actor.Terminal, createCommand(threads), cancellationToken)
            .ConfigureAwait(false);
        return map(outcome);
    }

    private static bool TryParseThreads(
        IReadOnlyList<string> arguments,
        string usage,
        out int threads,
        out IReadOnlyList<TerminalEntry>? error)
    {
        threads = 1;
        if (arguments.Count > 2)
        {
            error = [TerminalFormat.Error(usage)];
            return false;
        }

        if (arguments.Count == 2 &&
            !int.TryParse(arguments[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out threads))
        {
            error = [TerminalFormat.Error("Threads must be an integer.")];
            return false;
        }

        error = null;
        return true;
    }
}
