namespace NullByte.ScriptApi;

/// <summary>
/// Narrow script-facing API exposed to player scripts through the host object <c>nb</c>.
/// All gameplay calls are adapted through the game's command/query channel by the scripting host.
/// </summary>
public interface IScriptApi
{
    /// <summary>Writes a line to the script's output.</summary>
    void Print(string message);

    /// <summary>Botnet nodes and passive income.</summary>
    IScriptBotnetApi Botnet { get; }

    /// <summary>Reads the current player profile through a game query.</summary>
    Task<ScriptPlayerProfile> GetPlayerAsync();

    /// <summary>
    /// Starts a hack against the current server and waits for its timed operation to complete or be canceled.
    /// Command rejections throw <see cref="ScriptApiException"/>.
    /// </summary>
    Task<ScriptHackResult> HackAsync(int threads = 1);

    /// <summary>
    /// Starts a grow against the current server and waits for its timed operation to complete or be canceled.
    /// Command rejections throw <see cref="ScriptApiException"/>.
    /// </summary>
    Task<ScriptGrowResult> GrowAsync(int threads = 1);

    /// <summary>
    /// Starts a weaken against the current server and waits for its timed operation to complete or be canceled.
    /// Command rejections throw <see cref="ScriptApiException"/>.
    /// </summary>
    Task<ScriptWeakenResult> WeakenAsync(int threads = 1);

    /// <summary>
    /// Starts a backdoor installation on the current server and waits for its timed operation to complete or be canceled.
    /// Command rejections throw <see cref="ScriptApiException"/>.
    /// </summary>
    Task<ScriptBackdoorResult> BackdoorAsync();
}
