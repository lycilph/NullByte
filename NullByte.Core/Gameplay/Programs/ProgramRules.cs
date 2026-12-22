using NullByte.Core.Content;
using NullByte.Core.Gameplay.Network;

namespace NullByte.Core.Gameplay.Programs;

internal static class ProgramRules
{
    public static ProgramAvailability GetAvailability(
        ProgramDefinition definition,
        ProgramState programs,
        decimal money)
    {
        if (programs.IsOwned(definition.Id))
            return ProgramAvailability.AlreadyOwned;
        return money < definition.Price
            ? ProgramAvailability.InsufficientFunds
            : ProgramAvailability.Available;
    }

    public static bool OwnsOpenerFor(GameContent content, ProgramState programs, ServerPort port) =>
        !content.Programs.IsDefaultOrEmpty &&
        content.Programs.Any(program =>
            program is not null &&
            programs.IsOwned(program.Id) &&
            program.Effects.Any(effect =>
                effect is OpenServerPortEffect open &&
                open.Port == port));
}
