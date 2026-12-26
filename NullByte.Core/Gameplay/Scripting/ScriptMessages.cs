using NullByte.Core.Contracts;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Scripting;

public sealed record RecordScriptStartedCommand(
    string Hostname,
    string Filename,
    int Threads = 1,
    double RamCost = 0d) : ICommand<bool>;

public sealed record ScriptStarted(
    string Hostname,
    string Filename,
    int Threads,
    double RamCost) : GameEvent;

internal static class ScriptHandlers
{
    public static CommandResult<bool> Handle(
        RecordScriptStartedCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (string.IsNullOrWhiteSpace(command.Hostname) ||
            string.IsNullOrWhiteSpace(command.Filename) ||
            command.Threads <= 0 ||
            !double.IsFinite(command.RamCost) ||
            command.RamCost < 0d)
        {
            return CommandResult<bool>.Rejected("script-start-invalid", "The script start details are invalid.");
        }

        context.Emit(new ScriptStarted(
            command.Hostname.Trim(),
            command.Filename.Trim(),
            command.Threads,
            command.RamCost));
        return CommandResult<bool>.Success(true);
    }
}

internal static class ScriptFeatureRegistration
{
    public static void Register(GameHandlerRegistry registry)
    {
        registry.RegisterCommand<RecordScriptStartedCommand, bool>(
            new DelegateCommandHandler<RecordScriptStartedCommand, bool>(ScriptHandlers.Handle));
    }
}
