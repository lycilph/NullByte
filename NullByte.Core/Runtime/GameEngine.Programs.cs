using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<ProgramPurchaseResult> Handle(PurchaseProgramCommand command, Actor actor)
    {
        var definition = state.Content.FindProgram(command.ProgramId);
        if (definition is null)
        {
            return CommandResult<ProgramPurchaseResult>.Rejected(
                "program-not-found",
                "That program does not exist.");
        }

        var availability = ProgramRules.GetAvailability(definition, state.Programs, state.Player.Money);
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
            if (effect is not OpenServerPortEffect open ||
                !Enum.IsDefined(open.Port))
            {
                return CommandResult<ProgramPurchaseResult>.Rejected(
                    "invalid-program-effect",
                    $"{definition.Name} has an invalid effect.");
            }
        }

        state.Player.Money -= definition.Price;
        state.Programs.Add(definition.Id);
        Emit(new ProgramPurchased(definition.Id, definition.Price));
        return CommandResult<ProgramPurchaseResult>.Success(
            new ProgramPurchaseResult(definition.Id, definition.Name, definition.Price));
    }

    private ProgramCatalogView Handle(GetProgramCatalogQuery query)
    {
        var offers = state.Content.Programs
            .Select(definition => new ProgramOfferView(
                definition.Id,
                definition.Name,
                definition.Description,
                definition.Price,
                definition.Effects,
                state.Programs.IsOwned(definition.Id),
                ProgramRules.GetAvailability(definition, state.Programs, state.Player.Money)))
            .ToImmutableArray();
        return new ProgramCatalogView(offers);
    }

    private CommandResult<OpenServerPortResult> Handle(OpenServerPortCommand command, Actor actor)
    {
        if (!Enum.IsDefined(command.Port))
            return CommandResult<OpenServerPortResult>.Rejected("invalid-port", "That server port is invalid.");

        var target = state.Network.Get(state.Player.CurrentServer);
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
        if (!ProgramRules.OwnsOpenerFor(state.Content, state.Programs, command.Port))
        {
            return CommandResult<OpenServerPortResult>.Rejected(
                "program-required",
                $"You need an owned program that opens the {command.Port.ToString().ToLowerInvariant()} port.");
        }

        target.OpenPort(command.Port);
        var openedPorts = target.OpenPorts.Length;
        Emit(new ServerPortOpened(target.Hostname, command.Port, openedPorts, target.RequiredPorts));
        return CommandResult<OpenServerPortResult>.Success(
            new OpenServerPortResult(target.Hostname, command.Port, openedPorts, target.RequiredPorts));
    }
}
