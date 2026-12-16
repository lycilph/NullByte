using NullByte.Core.Gameplay;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Status : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("status", "Show player and runtime status.", "status", RequiredCapabilityId: "player.inspect");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: status", TerminalOutputKind.System));

        var outputSequence = context.BeginAsyncOutput();
        _ = ReportStatusInspectionAsync(context, outputSequence);

        var game = context.Game;
        var view = game.Current;
        var elapsed = game.Clock.SimulationTime.ToString(@"hh\:mm\:ss");
        List<TerminalOutputEntry> output =
        [
            new($"Player funds: ${view.PlayerMoney:N0}"),
            new($"Discovered servers: {view.DiscoveredServerCount}"),
            new("Skills:"),
            .. Enum.GetValues<NullByte.Domain.Players.SkillKind>().Select(kind =>
                new TerminalOutputEntry($"  {kind}: {view.SkillLevels.GetValueOrDefault(kind.ToString(), 1)} (XP: {view.SkillExperience.GetValueOrDefault(kind.ToString()):N0})")),
            new($"Game time: {elapsed}"),
            new($"Game speed: {game.Clock.SpeedMultiplier:0.##}x"),
            new($"Active operations: {view.Operations.Length}")
        ];

        foreach (var operation in view.Operations)
        {
            var progress = operation.Elapsed.TotalSeconds / operation.Duration.TotalSeconds * 100;
            output.Add(new TerminalOutputEntry($"  {operation.Type} {operation.Target}: {progress:0}%"));
        }

        return new TerminalResult(false, output);
    }

    private static async Task ReportStatusInspectionAsync(RoutineContext context, IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            _ = await context.Game.SubmitAsync(
                new StatusInspectedCommand(),
                RoutineContext.TerminalActor).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"Could not record status inspection: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}
