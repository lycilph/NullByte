using NullByte.Core.Gameplay.Networking;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using GameplayAnalyzeCommand = NullByte.Core.Gameplay.ServerActions.AnalyzeCommand;
using GameplayConnectCommand = NullByte.Core.Gameplay.Networking.ConnectCommand;
using GameplayHomeCommand = NullByte.Core.Gameplay.Networking.HomeCommand;
using GameplayScanCommand = NullByte.Core.Gameplay.Networking.ScanCommand;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Scan : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("scan", "Discover servers directly connected to the current server.", "scan", RequiredCapabilityId: "network.scan");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(
                new TerminalOutputEntry("Usage: scan", TerminalOutputKind.System));

        var outputSequence = context.BeginAsyncOutput();
        _ = ReportScanAsync(
            context,
            context.Game.SubmitAsync(new GameplayScanCommand(), RoutineContext.TerminalActor),
            outputSequence);

        return TerminalResult.Continue(
            new TerminalOutputEntry("Scanning connected servers...", TerminalOutputKind.System));
    }

    private static async Task ReportScanAsync(
        RoutineContext context,
        Task<CommandResult<ScanResult>> operation,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await operation.ConfigureAwait(false);
            if (!result.IsSuccess || result.Value is null)
            {
                context.PublishOutput(new TerminalOutputEntry(
                    result.Message ?? "The network scan failed.",
                    TerminalOutputKind.System));
                return;
            }

            context.PublishOutput(new TerminalOutputEntry(
                $"Scanning from {result.Value.SourceHostname}...",
                TerminalOutputKind.System));

            if (result.Value.ConnectedHostnames.Count == 0)
            {
                context.PublishOutput(new TerminalOutputEntry("No connected servers found."));
                return;
            }

            foreach (var hostname in result.Value.ConnectedHostnames)
                context.PublishOutput(new TerminalOutputEntry($"  {hostname}"));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"The network scan failed: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}

internal sealed class Analyze : IRoutine, IRoutineCompleter
{
    private readonly ServerHostnameCompleter completer = new();

    public RoutineDescriptor Descriptor { get; } =
        new("analyze", "Analyze a discovered server.", "analyze [hostname]",
            RequiredCapabilityId: "network.analyze",
            Arguments: [new("hostname", "Target server hostname; defaults to the current server.", false)]);

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count > 1)
            return TerminalResult.Continue(
                new TerminalOutputEntry("Usage: analyze [hostname]", TerminalOutputKind.System));

        var requestedHostname = arguments.Count == 1 ? arguments[0] : null;
        var displayHostname = requestedHostname ?? "current server";

        context.SetActiveOperation(new TerminalOperationProgress("analyze", displayHostname, 0));
        var outputSequence = context.BeginAsyncOutput();
        _ = ReportAnalysisAsync(context, context.Game, context.Queries, requestedHostname, outputSequence);

        return TerminalResult.Continue(
            new TerminalOutputEntry($"Analyzing {displayHostname}...", TerminalOutputKind.System));
    }

    public Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(
        CompletionContext context) => completer.GetCompletionsAsync(context);

    private static async Task ReportAnalysisAsync(
        RoutineContext context,
        IGame game,
        IGameQueries queries,
        string? requestedHostname,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        var hostname = requestedHostname ?? "current server";
        try
        {
            if (requestedHostname is null)
            {
                var profile = await queries.QueryAsync(new GetPlayerProfileQuery()).ConfigureAwait(false);
                if (profile.CurrentServerId is { } currentServerId)
                {
                    var currentServer = await queries.QueryAsync(
                        new GetServerDetailsQuery(currentServerId)).ConfigureAwait(false);
                    hostname = currentServer?.Hostname ?? hostname;
                    context.SetActiveOperation(new TerminalOperationProgress("analyze", hostname, 0));
                }
            }

            var operation = game.SubmitAsync(
                new GameplayAnalyzeCommand(requestedHostname),
                RoutineContext.TerminalActor);
            var result = await operation.ConfigureAwait(false);
            context.SetActiveOperation(null);

            if (!result.IsSuccess || result.Value is null)
            {
                context.PublishOutput(new TerminalOutputEntry(
                    result.Code == CommandResultCodes.OperationCanceled
                        ? $"Analysis of {hostname} canceled."
                        : result.Message ?? $"Analysis of {hostname} failed.",
                    TerminalOutputKind.System));
                return;
            }

            var analysis = result.Value;
            context.PublishOutput(new TerminalOutputEntry($"Server: {analysis.Hostname}", TerminalOutputKind.System));
            context.PublishOutput(new TerminalOutputEntry($"Root access: {(analysis.HasRootAccess ? "Yes" : "No")}"));
            context.PublishOutput(new TerminalOutputEntry($"Backdoor: {(analysis.HasBackdoor ? "Installed" : "Not installed")}"));
            context.PublishOutput(new TerminalOutputEntry($"Ports [required {analysis.RequiredPorts}]:"));
            foreach (var port in analysis.Ports)
                context.PublishOutput(new TerminalOutputEntry(
                    $"  {port.Port.ToString().ToUpperInvariant()}: {(port.IsOpen ? "Open" : "Closed")}"));
            context.PublishOutput(new TerminalOutputEntry($"Money: ${analysis.Money:N0} / ${analysis.MaximumMoney:N0}"));
            context.PublishOutput(new TerminalOutputEntry($"Security: {analysis.Security:F2} / {analysis.MinimumSecurity:F2}"));
            context.PublishOutput(new TerminalOutputEntry($"RAM: {analysis.RamGb:F2} GB"));
        }
        catch (Exception exception)
        {
            context.SetActiveOperation(null);
            context.PublishOutput(new TerminalOutputEntry(
                $"Analysis of {hostname} failed: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}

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

internal sealed class Home : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("home", "Return to the home server.", "home", RequiredCapabilityId: "network.connect");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(
                new TerminalOutputEntry("Usage: home", TerminalOutputKind.System));

        var outputSequence = context.BeginAsyncOutput();
        _ = ReportHomeAsync(
            context,
            context.Game.SubmitAsync(new GameplayHomeCommand(), RoutineContext.TerminalActor),
            outputSequence);

        return TerminalResult.Continue(
            new TerminalOutputEntry("Returning home...", TerminalOutputKind.System));
    }

    private static async Task ReportHomeAsync(
        RoutineContext context,
        Task<CommandResult<HomeResult>> operation,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess && result.Value is not null
                    ? $"Returned to {result.Value.Hostname}."
                    : result.Message ?? "Could not return home.",
                result.IsSuccess ? TerminalOutputKind.System : TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"Could not return home: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}
