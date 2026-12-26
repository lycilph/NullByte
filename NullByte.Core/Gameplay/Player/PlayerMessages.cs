using NullByte.Core.Contracts;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Player;

public sealed record SetHackingLevelResult(int HackingLevel, double HackingExperience);

public sealed record EarnMoneyCommand(decimal Amount, string Reason = "") : ICommand<decimal>;

public sealed record SetHackingLevelCommand(int Level) : ICommand<SetHackingLevelResult>;

public sealed record GetPlayerProfileQuery : IQuery<PlayerProfileQueryResult>;

public sealed record GetMoneyQuery : IQuery<decimal>;

public sealed record MoneyEarned(decimal Amount, decimal Balance, string Reason, Actor Actor) : GameEvent;

public sealed record RecordStatusInspectedCommand : ICommand<bool>;

public sealed record StatusInspected : GameEvent;
