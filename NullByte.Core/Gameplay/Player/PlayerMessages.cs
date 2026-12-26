using NullByte.Core.Contracts;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Player;

public sealed record GetPlayerProfileQuery : IQuery<PlayerProfileView>;

public sealed record SetHackingLevelCommand(int Level) : ICommand<SetHackingLevelResult>;

public sealed record SetHackingLevelResult(int HackingLevel, double HackingExperience);
