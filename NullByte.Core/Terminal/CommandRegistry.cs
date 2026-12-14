using System.Collections.Immutable;

namespace NullByte.Core.Terminal;

/// <summary>
/// Registers terminal commands and resolves canonical names and aliases
/// using case-insensitive, whitespace-normalized command paths.
/// Register all commands during composition, then seal the registry before dispatch begins.
/// </summary>
public sealed class CommandRegistry
{
    private readonly Dictionary<string, ICommand> canonicalCommands =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ICommand> commandsByName =
        new(StringComparer.OrdinalIgnoreCase);
    private bool isSealed;
    private ImmutableHashSet<string>? availableCapabilityIds;

    /// <summary>
    /// Gets the registered commands in deterministic canonical-name order.
    /// Aliases are not included.
    /// </summary>
    public IReadOnlyList<ICommand> Commands
    {
        get
        {
            var available = Volatile.Read(ref availableCapabilityIds);
            return canonicalCommands.Values
                .Where(command => IsAvailable(command, available))
                .OrderBy(command => command.Descriptor.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
    }

    /// <summary>Updates the capability set used to expose commands, aliases and completion suggestions.</summary>
    public void SetAvailableCapabilityIds(IEnumerable<string> capabilityIds)
    {
        ArgumentNullException.ThrowIfNull(capabilityIds);
        var values = capabilityIds.ToArray();
        if (values.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Capability identifiers cannot be null or whitespace.", nameof(capabilityIds));

        var available = values.ToImmutableHashSet(StringComparer.Ordinal);
        Volatile.Write(ref availableCapabilityIds, available);
    }

    public void Register(ICommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (isSealed)
            throw new InvalidOperationException("The terminal command registry is sealed.");

        var descriptor = command.Descriptor
            ?? throw new ArgumentException("A terminal command must provide a descriptor.", nameof(command));

        var name = NormalizeCommandPath(descriptor.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(descriptor.Description);
        ArgumentException.ThrowIfNullOrWhiteSpace(descriptor.Usage);
        if (descriptor.RequiredCapabilityId is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(descriptor.RequiredCapabilityId);

        ValidateArguments(descriptor.Arguments, nameof(command));

        var paths = new List<string> { name };
        if (descriptor.Aliases is not null)
        {
            foreach (var alias in descriptor.Aliases)
            {
                var normalizedAlias = NormalizeCommandPath(alias);
                ArgumentException.ThrowIfNullOrWhiteSpace(normalizedAlias);
                paths.Add(normalizedAlias);
            }
        }

        if (paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Count)
            throw new ArgumentException("A command cannot register the same name or alias more than once.", nameof(command));

        foreach (var path in paths)
        {
            if (commandsByName.ContainsKey(path))
                throw new InvalidOperationException(
                    $"A terminal command named '{path}' is already registered.");
        }

        canonicalCommands.Add(name, command);
        foreach (var path in paths)
            commandsByName.Add(path, command);
    }

    /// <summary>Clears capability filtering when the active game has no progression catalog.</summary>
    public void ClearAvailableCapabilityIds() =>
        Volatile.Write(ref availableCapabilityIds, null);

    /// <summary>
    /// Resolves a canonical command name or alias. Whitespace is normalized
    /// and matching is case-insensitive.
    /// </summary>
    public bool TryGetCommand(string name, out ICommand? command)
    {
        ArgumentNullException.ThrowIfNull(name);

        var available = Volatile.Read(ref availableCapabilityIds);
        if (commandsByName.TryGetValue(NormalizeCommandPath(name), out var registered) &&
            IsAvailable(registered, available))
        {
            command = registered;
            return true;
        }

        command = null;
        return false;
    }

    /// <summary>
    /// Resolves the longest registered command path at the start of tokenized input.
    /// </summary>
    public bool TryResolveCommand(
        IReadOnlyList<string> arguments,
        out ICommand? command,
        out int consumedTokenCount)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        command = null;
        consumedTokenCount = 0;

        for (var tokenCount = arguments.Count; tokenCount > 0; tokenCount--)
        {
            var path = NormalizeCommandPath(string.Join(' ', arguments.Take(tokenCount)));
            if (!commandsByName.TryGetValue(path, out var registered) ||
                !IsAvailable(registered, Volatile.Read(ref availableCapabilityIds)))
                continue;

            command = registered;
            consumedTokenCount = tokenCount;
            return true;
        }

        return false;
    }

    public void Seal() => isSealed = true;

    private static bool IsAvailable(ICommand command, ImmutableHashSet<string>? available) =>
        command.Descriptor.RequiredCapabilityId is null ||
        available is null ||
        available.Contains(command.Descriptor.RequiredCapabilityId);

    private static string NormalizeCommandPath(string? path) =>
        string.IsNullOrWhiteSpace(path)
            ? string.Empty
            : string.Join(' ', path.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static void ValidateArguments(
        IReadOnlyList<CommandArgumentDescriptor>? arguments,
        string parameterName)
    {
        if (arguments is null)
            return;

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var argument in arguments)
        {
            if (argument is null)
                throw new ArgumentException("Command argument metadata cannot contain null entries.", parameterName);

            ArgumentException.ThrowIfNullOrWhiteSpace(argument.Name);
            ArgumentException.ThrowIfNullOrWhiteSpace(argument.Description);

            if (argument.Name.Any(char.IsWhiteSpace))
                throw new ArgumentException("A command argument name cannot contain whitespace.", parameterName);

            if (!names.Add(argument.Name))
                throw new ArgumentException(
                    $"The command argument '{argument.Name}' is declared more than once.", parameterName);
        }
    }
}
