namespace NullByte.Core.Services;

/// <summary>
/// The outcome of an action on factions or augmentations.
/// </summary>
/// <param name="Succeeded">Whether it was done.</param>
/// <param name="Message">What to tell the player: what was done, or why it could not be.</param>
public sealed record ProgressionActionResult(bool Succeeded, string Message)
{
    public static ProgressionActionResult Ok(string message) => new(true, message);

    public static ProgressionActionResult Failed(string message) => new(false, message);
}
