namespace NullByte.Core.Views;

/// <summary>Small botnet summary published with every view; details are read with GetBotnetQuery.</summary>
public sealed record BotnetView(int NodeCount, int UpgradeCount, double ProductionPerSecond, decimal TotalEarned);
