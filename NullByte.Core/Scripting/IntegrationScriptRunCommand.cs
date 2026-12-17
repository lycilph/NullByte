using NullByte.Core.GameRuntime.Commands;
using NullByte.Domain;
using NullByte.Domain.Networking;

namespace NullByte.Core.Scripting;

/// <summary>
/// Authorizes an external integration's request to execute a script on a discovered server.
/// Actual process creation remains owned by <see cref="IScriptLauncher"/>.
/// </summary>
public sealed record IntegrationScriptRunCommand(Guid ServerId, string FileName) : ICommand<bool>;

public sealed class IntegrationScriptRunCommandHandler
    : ICommandHandler<IntegrationScriptRunCommand, bool>
{
    public CommandResult<bool> Handle(
        IntegrationScriptRunCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (command.ServerId == Guid.Empty || string.IsNullOrWhiteSpace(command.FileName))
            return CommandResult<bool>.Rejected("script-run-invalid", "A target server and script filename are required.");

        var serverId = new ServerId(command.ServerId);
        if (!state.Network.Contains(serverId))
            return CommandResult<bool>.Rejected("server-not-found", "The target server is not available.");

        if (state.Player.CurrentServerId != serverId)
            return CommandResult<bool>.Rejected(
                "script-run-not-connected",
                "You must be connected to the target server to execute a script.");

        if (!state.FileSystem.TryReadFile(serverId, command.FileName, out _))
            return CommandResult<bool>.Rejected("file-not-found", $"Script file '{command.FileName}' was not found.");

        return CommandResult<bool>.Success(true);
    }
}
