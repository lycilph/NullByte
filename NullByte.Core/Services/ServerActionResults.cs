namespace NullByte.Core.Services;

/// <summary>
/// Describes the outcome of a completed hack operation.
/// </summary>
/// <param name="Succeeded">
/// Whether the hacking attempt succeeded.
/// </param>
/// <param name="FailureMessage"></param>
/// <param name="MoneyStolen">
/// The amount of money actually removed from the target server.
/// </param>
/// <param name="ExperienceGained">
/// The hacking experience awarded to the player.
/// </param>
/// <param name="SecurityIncrease">
/// The amount by which the target server's security increased.
/// </param>
/// <param name="Duration">
/// The amount of game time taken by the operation.
/// </param>
public sealed record HackResult(
    bool Succeeded,
    string FailureMessage,
    double MoneyStolen,
    double ExperienceGained,
    double SecurityIncrease,
    TimeSpan Duration)
{
    public static HackResult Failed(string msg) => new(false, msg, 0, 0, 0, TimeSpan.Zero);
}

/// <summary>
/// Describes the outcome of a completed grow operation.
/// </summary>
/// <param name="Succeeded"></param>
/// <param name="FailureMessage"></param>
/// <param name="MoneyGrown">
/// The amount of money actually added to the target server.
/// </param>
/// <param name="ExperienceGained">
/// The hacking experience awarded to the player.
/// </param>
/// <param name="SecurityIncrease">
/// The amount by which the target server's security increased.
/// </param>
/// <param name="Duration">
/// The amount of game time taken by the operation.
/// </param>
public sealed record GrowResult(
    bool Succeeded,
    string FailureMessage,
    double MoneyGrown,
    double ExperienceGained,
    double SecurityIncrease,
    TimeSpan Duration)
{
    public static GrowResult Failed(string msg) => new(false, msg, 0, 0, 0, TimeSpan.Zero);
}

/// <summary>
/// Describes the outcome of a completed weaken operation.
/// </summary>
/// <param name="Succeeded"></param>
/// <param name="FailureMessage"></param>
/// <param name="SecurityDecrease">
/// The amount by which the target server's security was actually
/// reduced.
/// </param>
/// <param name="ExperienceGained">
/// The hacking experience awarded to the player.
/// </param>
/// <param name="Duration">
/// The amount of game time taken by the operation.
/// </param>
public sealed record WeakenResult(
    bool Succeeded,
    string FailureMessage,
    double SecurityDecrease,
    double ExperienceGained,
    TimeSpan Duration)
{
    public static WeakenResult Failed(string msg) => new(false, msg, 0, 0, TimeSpan.Zero);
}

/// <summary>
/// Describes the outcome of a completed backdoor operation.
/// </summary>
/// <param name="Succeeded"></param>
/// <param name="FailureMessage"></param>
/// <param name="Duration">
/// The amount of game time taken by the operation.
/// </param>
public sealed record BackdoorResult(
    bool Succeeded,
    string FailureMessage,
    TimeSpan Duration)
{
    public static BackdoorResult Failed(string msg) => new(false, msg, TimeSpan.Zero);
}

/// <summary>
/// Describes the outcome of a completed nuke operation.
/// </summary>
public sealed record NukeResult(
    bool Succeeded,
    string FailureMessage)
{
    public static NukeResult Success() => new(true, "");
    public static NukeResult Failed(string msg) => new(false, msg);
}
/// <summary>
/// Describes the outcome of opening a port on a server.
/// </summary>
/// <param name="Succeeded"></param>
/// <param name="FailureMessage"></param>
/// <param name="Port">The ID of the port that was asked for.</param>
public sealed record OpenPortResult(
    bool Succeeded,
    string FailureMessage,
    string Port)
{
    public static OpenPortResult Success(string port) => new(true, "", port);
    public static OpenPortResult Failed(string port, string msg) => new(false, msg, port);
}

/// <summary>
/// One port a server exposes, and whether it is open.
/// </summary>
/// <param name="Id">The stable port ID, for example <c>ssh</c>.</param>
/// <param name="Name">The display name, for example <c>SSH</c>.</param>
/// <param name="Number">The conventional port number.</param>
/// <param name="IsOpen">Whether the port has been opened.</param>
public sealed record PortStatus(string Id, string Name, int Number, bool IsOpen);
