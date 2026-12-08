using NullByte.Core.Gameplay;

using NullByte.Core.Terminal;

namespace NullByte.Core.Terminal.Commands;

internal sealed class ScanTerminalCommand : ITerminalCommand
{
    public TerminalCommandDescriptor Descriptor { get; } =
        new("scan", "Discover servers directly connected to the current server.", "scan");

    public TerminalCommandResult Execute(TerminalCommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalCommandResult.Continue(
                new TerminalOutputEntry("Usage: scan", TerminalOutputKind.System));

        _ = ReportScanAsync(
            context,
            context.Game.SubmitAsync(new ScanCommand(), TerminalCommandContext.TerminalActor));

        return TerminalCommandResult.Continue(
            new TerminalOutputEntry("Scanning connected servers...", TerminalOutputKind.Narrative));
    }

    private static async Task ReportScanAsync(
        TerminalCommandContext context,
        Task<CommandResult<ScanResult>> operation)
    {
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
                TerminalOutputKind.Narrative));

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

internal sealed class AnalyzeTerminalCommand : ITerminalCommand, ITerminalCommandCompleter
{
    private readonly ServerHostnameTerminalCommandCompleter completer = new();

    public TerminalCommandDescriptor Descriptor { get; } =
        new("analyze", "Analyze a discovered server.", "analyze [hostname]",
            Arguments: [new("hostname", "Target server hostname; defaults to the current server.", false)]);

    public TerminalCommandResult Execute(TerminalCommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count > 1)
            return TerminalCommandResult.Continue(
                new TerminalOutputEntry("Usage: analyze [hostname]", TerminalOutputKind.System));

        var hostname = arguments.Count == 1
            ? arguments[0]
            : FindCurrentHostname(context.Game.Current) ?? "current server";

        context.SetActiveOperation(new TerminalOperationProgress("analyze", hostname, 0));
        _ = ReportAnalysisAsync(
            context,
            hostname,
            context.Game.SubmitAsync(
                new AnalyzeCommand(arguments.Count == 1 ? arguments[0] : null),
                TerminalCommandContext.TerminalActor));

        return TerminalCommandResult.Continue(
            new TerminalOutputEntry($"Analyzing {hostname}...", TerminalOutputKind.Narrative));
    }

    public IReadOnlyList<TerminalCommandSuggestion> GetCompletions(
        TerminalCommandCompletionContext context) => completer.GetCompletions(context);

    private static string? FindCurrentHostname(GameView view) =>
        view.DiscoveredServers
            .FirstOrDefault(server => server.Id == view.CurrentServerId)
            ?.Hostname;

    private static async Task ReportAnalysisAsync(
        TerminalCommandContext context,
        string hostname,
        Task<CommandResult<AnalyzeResult>> operation)
    {
        try
        {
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
            context.PublishOutput(new TerminalOutputEntry($"Server: {analysis.Hostname}", TerminalOutputKind.Narrative));
            context.PublishOutput(new TerminalOutputEntry($"Root access: {(analysis.HasRootAccess ? "Yes" : "No")}"));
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

internal sealed class ConnectTerminalCommand : ITerminalCommand, ITerminalCommandCompleter
{
    public TerminalCommandDescriptor Descriptor { get; } =
        new("connect", "Connect to an adjacent discovered server.", "connect <hostname>",
            Arguments: [new("hostname", "Adjacent discovered server hostname.", true)]);

    public TerminalCommandResult Execute(TerminalCommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return TerminalCommandResult.Continue(
                new TerminalOutputEntry("Usage: connect <hostname>", TerminalOutputKind.System));

        _ = ReportConnectionAsync(
            context,
            arguments[0],
            context.Game.SubmitAsync(
                new ConnectCommand(arguments[0]),
                TerminalCommandContext.TerminalActor));

        return TerminalCommandResult.Continue(
            new TerminalOutputEntry($"Connecting to {arguments[0]}...", TerminalOutputKind.Narrative));
    }

    public IReadOnlyList<TerminalCommandSuggestion> GetCompletions(
        TerminalCommandCompletionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.ArgumentIndex != 0)
            return [];

        var current = context.GameView.DiscoveredServers
            .FirstOrDefault(server => server.Id == context.GameView.CurrentServerId);
        if (current is null)
            return [];

        var adjacentIds = current.ConnectedServerIds.ToHashSet(StringComparer.Ordinal);
        return context.GameView.DiscoveredServers
            .Where(server => server.Id != current.Id && adjacentIds.Contains(server.Id))
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .Select(server => new TerminalCommandSuggestion(server.Hostname, server.Hostname))
            .ToArray();
    }

    private static async Task ReportConnectionAsync(
        TerminalCommandContext context,
        string hostname,
        Task<CommandResult<ConnectResult>> operation)
    {
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess && result.Value is not null
                    ? $"Connected to {result.Value.Hostname}."
                    : result.Message ?? $"Could not connect to {hostname}.",
                result.IsSuccess ? TerminalOutputKind.Narrative : TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"Could not connect to {hostname}: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}

internal sealed class HomeTerminalCommand : ITerminalCommand
{
    public TerminalCommandDescriptor Descriptor { get; } =
        new("home", "Return to the home server.", "home");

    public TerminalCommandResult Execute(TerminalCommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalCommandResult.Continue(
                new TerminalOutputEntry("Usage: home", TerminalOutputKind.System));

        _ = ReportHomeAsync(context,
            context.Game.SubmitAsync(new HomeCommand(), TerminalCommandContext.TerminalActor));

        return TerminalCommandResult.Continue(
            new TerminalOutputEntry("Returning home...", TerminalOutputKind.Narrative));
    }

    private static async Task ReportHomeAsync(
        TerminalCommandContext context,
        Task<CommandResult<HomeResult>> operation)
    {
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess && result.Value is not null
                    ? $"Returned to {result.Value.Hostname}."
                    : result.Message ?? "Could not return home.",
                result.IsSuccess ? TerminalOutputKind.Narrative : TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"Could not return home: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}
