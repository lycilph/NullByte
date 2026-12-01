using NullByte.ConsoleUI.Dialogue;

namespace NullByte.ConsoleUI.Commands.Groups;

/// <summary>Opens the interactive SYSTEM channel.</summary>
public sealed class DialogueCommands(DialogueController controller) : ICommandGroup
{
    public void Register(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition(
            "system",
            "system",
            "Open the interactive channel to SYSTEM.",
            HandleAsync)
        {
            MaxArgs = 0
        });
    }

    private Task HandleAsync(IReadOnlyList<string> arguments)
    {
        controller.Open();
        return Task.CompletedTask;
    }
}
