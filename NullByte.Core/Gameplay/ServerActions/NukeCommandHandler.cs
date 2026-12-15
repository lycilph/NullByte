using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay.ServerActions;

public sealed class NukeCommandHandler(SkillFormulas skills, ProgramCatalog catalog) : ICommandHandler<NukeCommand, NukeResult>
{
    private readonly CapabilityAvailability capabilities = new(catalog);
    public CommandResult<NukeResult> Handle(NukeCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        if (!capabilities.IsAvailable(state, "action.nuke"))
            return CommandResult<NukeResult>.Rejected("capability-required", "The NUKE capability is not available.");

        if (!ServerTargetResolver.TryResolve(state, command.Hostname, out var server, out var code, out var message))
            return CommandResult<NukeResult>.Rejected(code, message);

        if (server.HasRootAccess)
            return CommandResult<NukeResult>.Rejected("already-rooted", "Root access is already available.");
        if (skills.CalculateLevel(NullByte.Domain.Players.SkillKind.Hacking, state.Player.Skills.GetExperience(NullByte.Domain.Players.SkillKind.Hacking)) < server.RequiredHackingLevel)
            return CommandResult<NukeResult>.Rejected("hacking-level-too-low", $"Hacking level {server.RequiredHackingLevel} is required.");
        if (server.OpenedPorts.Count < server.RequiredPorts)
            return CommandResult<NukeResult>.Rejected("not-enough-open-ports", $"The server requires {server.RequiredPorts} open ports; {server.OpenedPorts.Count} are open.");

        server.GrantRootAccess();
        context.PublishFact(new RootAccessGainedFact(server.Id.Value, server.Hostname));
        return CommandResult<NukeResult>.Success(new NukeResult(server.Hostname));
    }
}
