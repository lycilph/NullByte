using NullByte.Core.GameRuntime;
using GameplayAnalyzeCommand = NullByte.Core.Gameplay.ServerActions.AnalyzeCommand;

namespace NullByte.Core.Terminal.Commands;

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
