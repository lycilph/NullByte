namespace NullByte.Presentation.Services;

/// <summary>
/// Defines the supported game-speed multipliers used by the settings UI and application startup.
/// </summary>
public static class GameSpeedOptions
{
    public static IReadOnlyList<double> Multipliers { get; } =
        Array.AsReadOnly<double>([0, 0.25, 0.5, 1, 2, 4, 8, 16]);

    public static double Normalize(double multiplier) =>
        Multipliers.FirstOrDefault(
            supported => Math.Abs(supported - multiplier) < 0.000001,
            1.0);
}
