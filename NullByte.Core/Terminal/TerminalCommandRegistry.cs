namespace NullByte.Core.Terminal;

/// <summary>
/// Registers terminal commands and resolves them by case-insensitive command name.
/// Register all commands during composition, then seal the registry before dispatch begins.
/// </summary>
public sealed class TerminalCommandRegistry
{
    private readonly Dictionary<string, ITerminalCommand> commands =
        new(StringComparer.OrdinalIgnoreCase);
    private bool isSealed;

    /// <summary>
    /// Gets the registered commands in deterministic name order.
    /// </summary>
    public IReadOnlyList<ITerminalCommand> Commands =>
        commands.Values
            .OrderBy(command => command.Descriptor.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public void Register(ITerminalCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (isSealed)
            throw new InvalidOperationException("The terminal command registry is sealed.");

        var descriptor = command.Descriptor
            ?? throw new ArgumentException("A terminal command must provide a descriptor.", nameof(command));

        ArgumentException.ThrowIfNullOrWhiteSpace(descriptor.Name);
        if (descriptor.Name.Any(char.IsWhiteSpace))
            throw new ArgumentException("A terminal command name cannot contain whitespace.", nameof(command));

        ArgumentException.ThrowIfNullOrWhiteSpace(descriptor.Description);
        ArgumentException.ThrowIfNullOrWhiteSpace(descriptor.Usage);

        if (!commands.TryAdd(descriptor.Name, command))
            throw new InvalidOperationException(
                $"A terminal command named '{descriptor.Name}' is already registered.");
    }

    public bool TryGetCommand(string name, out ITerminalCommand? command)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (commands.TryGetValue(name, out var registered))
        {
            command = registered;
            return true;
        }

        command = null;
        return false;
    }

    public void Seal() => isSealed = true;
}
