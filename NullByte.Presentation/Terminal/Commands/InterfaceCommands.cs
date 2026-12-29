using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Application.Interface;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class InterfaceCommands
{
    private readonly IGame game;
    private readonly IInterfaceSelection? selection;

    public InterfaceCommands(IGame game, IInterfaceSelection? selection)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
        this.selection = selection;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "interface",
            "  interface [classic|enhanced] List or switch the presentation interface",
            IsInterfaceAvailable,
            ExecuteAsync,
            [new TerminalArgumentCompletion(components.InterfaceOptions)])
    ];

    public async Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (selection is null)
            return [TerminalFormat.Error("Interface selection is not configured.")];

        if (arguments.Count == 1)
            return ListInterfaces();

        if (arguments.Count != 2)
            return [TerminalFormat.Error("Usage: interface [classic|enhanced]")];

        if (!InterfaceKinds.TryParse(arguments[1], out var kind))
            return [TerminalFormat.Error($"Unknown interface: '{arguments[1]}'. Use 'classic' or 'enhanced'.")];

        var result = await selection.SelectAsync(kind, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Unable to switch interfaces.")];

        return [new TerminalEntry(
            $"Interface set to {InterfaceKinds.ToDisplayName(kind)}.",
            TerminalEntryKind.System)];
    }

    private bool IsInterfaceAvailable() =>
        game.Current.Hardware?.PresentationUnlockIds.Contains(
            PresentationUnlockIds.EnhancedInterface,
            StringComparer.Ordinal) == true;

    private IReadOnlyList<TerminalEntry> ListInterfaces()
    {
        var lines = new List<TerminalEntry> { new("Interfaces:", TerminalEntryKind.System) };
        foreach (var option in selection!.GetOptions())
        {
            var status = option switch
            {
                { IsAvailable: false } => "locked (requires Kestrel-IX)",
                { IsCurrent: true } => "current",
                _ => "available"
            };
            lines.Add(new TerminalEntry(
                $"  {InterfaceKinds.ToPreference(option.Kind)} — {option.Name} ({status})",
                TerminalEntryKind.Output));
        }

        return lines;
    }
}
