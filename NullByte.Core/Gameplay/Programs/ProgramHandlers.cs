using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Core.Gameplay.Programs;

internal static class ProgramHandlers
{
    public static CommandResult<ProgramPurchaseResult> Handle(
        PurchaseProgramCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        var definition = context.Content.FindProgram(command.ProgramId);
        if (definition is null)
        {
            return CommandResult<ProgramPurchaseResult>.Rejected(
                "program-not-found",
                "That program does not exist.");
        }

        var availability = context.Programs.GetAvailability(definition, context.Player.Money);
        switch (availability)
        {
            case ProgramAvailability.Available:
                break;
            case ProgramAvailability.AlreadyOwned:
                return CommandResult<ProgramPurchaseResult>.Rejected(
                    "program-already-owned",
                    $"You already own {definition.Name}.");
            case ProgramAvailability.InsufficientFunds:
                return CommandResult<ProgramPurchaseResult>.Rejected(
                    "insufficient-funds",
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"{definition.Name} costs ${definition.Price:N0}."));
            default:
                return CommandResult<ProgramPurchaseResult>.Rejected(
                    "program-not-available",
                    $"{definition.Name} is not available.");
        }

        foreach (var effect in definition.Effects)
        {
            switch (effect)
            {
                case OpenServerPortEffect open when Enum.IsDefined(open.Port):
                case GrantUnlockEffect grant when !string.IsNullOrWhiteSpace(grant.UnlockId):
                    break;
                default:
                    return CommandResult<ProgramPurchaseResult>.Rejected(
                        "invalid-program-effect",
                        $"{definition.Name} has an invalid effect.");
            }
        }

        context.Player.Money -= definition.Price;
        context.Programs.Add(definition.Id);
        context.Emit(new ProgramPurchased(definition.Id, definition.Price));
        foreach (var effect in definition.Effects)
        {
            if (effect is GrantUnlockEffect grant)
            {
                var wasUnlocked = context.Chronicle.IsUnlocked(grant.UnlockId);
                context.Chronicle.Grant(Lifetime.Permanent, grant.UnlockId);
                if (!wasUnlocked)
                    context.Emit(new UnlockGranted(grant.UnlockId, Lifetime.Permanent));
            }
        }
        return CommandResult<ProgramPurchaseResult>.Success(
            new ProgramPurchaseResult(definition.Id, definition.Name, definition.Price));
    }

    public static ProgramCatalogQueryResult Handle(GetProgramCatalogQuery query, IGameQueryContext context)
    {
        var offers = context.Content.Programs
            .Select(definition => new ProgramOfferQueryResult(
                definition.Id,
                definition.Name,
                definition.Description,
                definition.Price,
                definition.Effects,
                context.Programs.IsOwned(definition.Id),
                context.Programs.GetAvailability(definition, context.Player.Money)))
            .ToImmutableArray();
        return new ProgramCatalogQueryResult(offers);
    }

    public static CommandResult<OpenServerPortResult> Handle(
        OpenServerPortCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (!Enum.IsDefined(command.Port))
            return CommandResult<OpenServerPortResult>.Rejected("invalid-port", "That server port is invalid.");

        var target = context.Network.Get(context.Player.CurrentServerId);
        if (!target.SupportedPorts.Contains(command.Port))
        {
            return CommandResult<OpenServerPortResult>.Rejected(
                "port-not-supported",
                $"Server '{target.Hostname}' does not expose a {command.Port.ToString().ToLowerInvariant()} port.");
        }
        if (target.HasPortOpen(command.Port))
        {
            return CommandResult<OpenServerPortResult>.Rejected(
                "port-already-open",
                $"The {command.Port.ToString().ToLowerInvariant()} port on {target.Hostname} is already open.");
        }
        if (!context.Programs.OwnsOpenerFor(context.Content, command.Port))
        {
            return CommandResult<OpenServerPortResult>.Rejected(
                "program-required",
                $"You need an owned program that opens the {command.Port.ToString().ToLowerInvariant()} port.");
        }

        target.OpenPort(command.Port);
        var openedPorts = target.OpenPorts.Length;
        context.Emit(new ServerPortOpened(target.Hostname, command.Port, openedPorts, target.RequiredPorts));
        return CommandResult<OpenServerPortResult>.Success(
            new OpenServerPortResult(target.Hostname, command.Port, openedPorts, target.RequiredPorts));
    }
}
