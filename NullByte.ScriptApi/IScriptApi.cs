namespace NullByte.ScriptApi;

/// <summary>
/// Narrow script-facing API exposed to player scripts through the host object <c>nb</c>.
/// All gameplay calls are adapted through the game's command/query channel by the scripting host.
/// </summary>
public interface IScriptApi
{
    /// <summary>Writes a line to the script's output.</summary>
    void Print(string message);

    /// <summary>Reads the current player profile through a game query.</summary>
    Task<ScriptPlayerProfile> GetPlayerAsync();

    /// <summary>
    /// Starts a hack against the current server and waits for its timed operation to complete or be canceled.
    /// Command rejections throw <see cref="ScriptApiException"/>.
    /// </summary>
    Task<ScriptHackResult> HackAsync(int threads = 1);
}