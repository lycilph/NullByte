namespace NullByte.Core.Gameplay.Botnet;

public sealed record BotnetPurchaseResult(bool Succeeded, string? FailureMessage, decimal Cost, int NodeIndex)
{
    public static BotnetPurchaseResult Failed(string message) => new(false, message, 0m, -1);
}
