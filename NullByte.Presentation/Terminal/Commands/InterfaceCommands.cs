using NullByte.Presentation.Interface;
using NullByte.Presentation.Settings;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class InterfaceCommands
{
    private readonly IInterfaceSelection? selection;

    public InterfaceCommands(IInterfaceSelection? selection)
    {
        this.selection = selection;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "interface",
            "  interface [blue|enhanced] List or switch the presentation interface",
            static () => true,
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
            return [TerminalFormat.Error("Usage: interface [blue|enhanced]")];

        if (!InterfaceKinds.TryParse(arguments[1], out var kind))
            return [TerminalFormat.Error($"Unknown interface: '{arguments[1]}'. Use 'blue' or 'enhanced'.")];

        var result = await selection.SelectAsync(kind, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Unable to switch interfaces.")];

        return [new TerminalEntry(
            $"Interface set to {InterfaceKinds.ToDisplayName(kind)}.",
            TerminalEntryKind.System)];
    }

    private IReadOnlyList<TerminalEntry> ListInterfaces()
    {
        var lines = new List<TerminalEntry> { new("Interfaces:", TerminalEntryKind.System) };
        foreach (var option in selection!.GetOptions())
        {
            var status = !option.IsAvailable
                ? "locked (requires Kestrel-IX)"
                : option.IsCurrent
                    ? "current"
                    : "available";
            lines.Add(new TerminalEntry(
                $"  {InterfaceKinds.ToPreference(option.Kind)} — {option.Name} ({status})",
                TerminalEntryKind.Output));
        }

        return lines;
    }
}
