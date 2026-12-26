using NullByte.Core.Contracts;

namespace NullByte.Core.Gameplay.Economy;

public sealed record EarnMoneyCommand(decimal Amount, string Reason = "") : ICommand<decimal>;

public sealed record GetMoneyQuery : IQuery<decimal>;

public sealed record MoneyEarned(decimal Amount, decimal Balance, string Reason, Actor Actor) : GameEvent;
