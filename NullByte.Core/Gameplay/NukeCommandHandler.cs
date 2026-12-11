using NullByte.Domain;
using NullByte.Domain.Progression;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay;

public sealed class NukeCommandHandler(SkillFormulas skills) : ICommandHandler<NukeCommand, NukeResult>
{
    public CommandResult<NukeResult> Handle(NukeCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        if (!state.Player.OwnsProgram(ProgramIds.Nuke))
            return CommandResult<NukeResult>.Rejected("program-required", "You need the NUKE program.");
        if (state.Player.CurrentServerId is not { } currentServerId)
            return CommandResult<NukeResult>.Rejected("not-connected", "You are not connected to a server.");

        var server = state.Network.GetServer(currentServerId);
        if (!state.Player.HasDiscoveredServer(server.Id))
            return CommandResult<NukeResult>.Rejected("server-not-discovered", "You must discover the server before attempting to nuke it.");
        if (server.HasRootAccess)
            return CommandResult<NukeResult>.Rejected("already-rooted", "Root access is already available.");
        if (skills.CalculateLevel(NullByte.Domain.Players.SkillKind.Hacking, state.Player.Skills.GetExperience(NullByte.Domain.Players.SkillKind.Hacking)) < server.RequiredHackingLevel)
            return CommandResult<NukeResult>.Rejected("hacking-level-too-low", $"Hacking level {server.RequiredHackingLevel} is required.");
        if (server.OpenedPorts.Count < server.RequiredPorts)
            return CommandResult<NukeResult>.Rejected("not-enough-open-ports", $"The server requires {server.RequiredPorts} open ports; {server.OpenedPorts.Count} are open.");

        server.GrantRootAccess();
        return CommandResult<NukeResult>.Success(new NukeResult(server.Hostname));
    }
}
