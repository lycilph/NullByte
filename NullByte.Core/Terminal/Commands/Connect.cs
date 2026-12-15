using NullByte.Core.Gameplay.Networking;
using GameplayConnectCommand = NullByte.Core.Gameplay.Networking.ConnectCommand;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Connect : IRoutine, IRoutineCompleter
{
    public RoutineDescriptor Descriptor { get; } =
        new("connect", "Connect to an adjacent discovered server.", "connect <hostname>",
            RequiredCapabilityId: "network.connect",
            Arguments: [new("hostname", "Adjacent discovered server hostname.", true)]);

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return TerminalResult.Continue(
                new TerminalOutputEntry("Usage: connect <hostname>", TerminalOutputKind.System));

        var outputSequence = context.BeginAsyncOutput();
        _ = ReportConnectionAsync(
            context,
            arguments[0],
            context.Game.SubmitAsync(
                new GameplayConnectCommand(arguments[0]),
                RoutineContext.TerminalActor),
            outputSequence);

        return TerminalResult.Continue(
            new TerminalOutputEntry($"Connecting to {arguments[0]}...", TerminalOutputKind.System));
    }

    public async Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(
        CompletionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.ArgumentIndex != 0)
            return [];

        var profile = await context.Queries.QueryAsync(
            new GetPlayerProfileQuery(),
            context.CancellationToken).ConfigureAwait(false);
        if (profile.CurrentServerId is not { } currentServerId)
            return [];

        var network = await context.Queries.QueryAsync(
            new GetNetworkOverviewQuery(),
            context.CancellationToken).ConfigureAwait(false);
        var current = network.DiscoveredServers.FirstOrDefault(server => server.Id == currentServerId);
        if (current is null)
            return [];

        var adjacentIds = current.ConnectedDiscoveredServerIds.ToHashSet();
        return network.DiscoveredServers
            .Where(server => server.Id != current.Id && (adjacentIds.Contains(server.Id) || server.HasBackdoor))
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .Select(server => new CommandSuggestion(server.Hostname, server.Hostname))
            .ToArray();
    }

    private static async Task ReportConnectionAsync(
        RoutineContext context,
        string hostname,
        Task<CommandResult<ConnectResult>> operation,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess && result.Value is not null
                    ? $"Connected to {result.Value.Hostname}."
                    : result.Message ?? $"Could not connect to {hostname}.",
                result.IsSuccess ? TerminalOutputKind.System : TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"Could not connect to {hostname}: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}
