using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class SimulationCommands
{
    private readonly IGame game;

    public SimulationCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors() =>
    [
        new(
            "speed",
            "  speed <multiplier>   Set simulation speed (0.1 to 100)",
            static () => true,
            SetSpeedAsync),
        new(
            "pause",
            "  pause / resume       Pause or resume the simulation",
            static () => true,
            (_, cancellationToken) => SetPausedAsync(true, cancellationToken)),
        new(
            "resume",
            "  pause / resume       Pause or resume the simulation",
            static () => true,
            (_, cancellationToken) => SetPausedAsync(false, cancellationToken))
    ];

    public async Task<IReadOnlyList<TerminalEntry>> SetSpeedAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 2 ||
            !double.TryParse(arguments[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var speed))
        {
            return [TerminalFormat.Error("Usage: speed <multiplier>")];
        }

        var result = await game.SendAsync(new SetSimulationSpeedCommand(speed), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Simulation speed set to {result.Value.ToString("0.##", CultureInfo.InvariantCulture)}x.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to set simulation speed.")];
    }

    public async Task<IReadOnlyList<TerminalEntry>> SetPausedAsync(bool paused, CancellationToken cancellationToken)
    {
        var result = await game.SendAsync(new SetPausedCommand(paused), Actor.Terminal, cancellationToken);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Unable to change simulation pause state.")];

        return [new(paused ? "Simulation paused." : "Simulation resumed.", TerminalEntryKind.Output)];
    }
}
