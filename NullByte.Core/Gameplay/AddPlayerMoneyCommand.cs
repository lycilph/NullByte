namespace NullByte.Core.Gameplay;

/// <summary>Outcome of a successful player-money addition.</summary>
public sealed record AddPlayerMoneyResult(decimal AmountAdded, decimal PlayerMoney);

/// <summary>Adds money to the player. Developer/playtesting use only (debug panel).</summary>
public sealed record AddPlayerMoneyCommand(decimal Amount) : ICommand<AddPlayerMoneyResult>;
