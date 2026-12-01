using System.Diagnostics.CodeAnalysis;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.Commands;

public sealed class CommandRegistry
{
    private readonly Dictionary<string, CommandDefinition> commands = new(StringComparer.OrdinalIgnoreCase);
    private int maxWords = 1;
    private readonly NullByte.Core.Domain.NarrativeState? narrative;
    private readonly ProgramService? programs;

    public CommandRegistry(NullByte.Core.Domain.NarrativeState? narrative = null, ProgramService? programs = null)
    {
        this.narrative = narrative;
        this.programs = programs;
    }

    public IReadOnlyCollection<CommandDefinition> Commands =>
        commands.Values
            .Distinct()
            .Where(IsAvailable)
            .OrderBy(command => command.Name)
            .ToArray();

    internal IReadOnlyCollection<CommandDefinition> RegisteredCommands =>
        commands.Values.Distinct().ToArray();

    public void Register(CommandDefinition command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.Hotkey is { } hotkey && RegisteredCommands.Any(existing =>
                existing.Hotkey is { } registered &&
                registered.Key == hotkey.Key &&
                (registered.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) ==
                (hotkey.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt))))
        {
            throw new InvalidOperationException(
                $"The hotkey '{hotkey}' is already assigned to another command.");
        }

        RegisterName(command.Name, command);
        foreach (var alias in command.Aliases)
            RegisterName(alias, command);
    }

    public bool TryGet(string name, out CommandDefinition? command)
    {
        if (commands.TryGetValue(name, out command) && IsAvailable(command))
            return true;

        command = null;
        return false;
    }

    /// <summary>
    /// Finds the longest registered name that is a prefix of the typed tokens,
    /// so "botnet buy" wins over "botnet".
    /// </summary>
    public bool TryResolve(
        IReadOnlyList<string> tokens,
        [NotNullWhen(true)] out CommandDefinition? command,
        out int wordsConsumed)
    {
        for (var n = Math.Min(maxWords, tokens.Count); n >= 1; n--)
        {
            if (commands.TryGetValue(string.Join(' ', tokens.Take(n)), out command))
            {
                wordsConsumed = n;
                if (!IsAvailable(command))
                {
                    command = null;
                    wordsConsumed = 0;
                    return false;
                }

                return true;
            }
        }

        command = null;
        wordsConsumed = 0;
        return false;
    }

    /// <summary>Commands whose name extends this one: "botnet" -> "botnet buy", "botnet upgrade".</summary>
    public IEnumerable<CommandDefinition> Subcommands(CommandDefinition command)
        => Commands.Where(c => c.Name.StartsWith(command.Name + " ", StringComparison.OrdinalIgnoreCase));

    private bool IsAvailable(CommandDefinition command)
    {
        if (narrative is not null)
        {
            if (command.Debug && !narrative.IsFreeplay)
                return false;
            if (!command.Debug && !narrative.HasCapability(CommandCapabilityMap.GetRequiredCapability(command.Name)))
                return false;
        }
        return command.RequiredProgram is null || programs?.HasProgram(command.RequiredProgram) == true;
    }

    private void RegisterName(string name, CommandDefinition command)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || string.Join(' ', words) != name)
            throw new ArgumentException($"Invalid command name '{name}'.", nameof(name));

        if (!commands.TryAdd(name, command))
            throw new InvalidOperationException($"A command named '{name}' is already registered.");

        maxWords = Math.Max(maxWords, words.Length);
    }
}