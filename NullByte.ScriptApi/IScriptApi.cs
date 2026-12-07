namespace NullByte.ScriptApi;

/// <summary>
/// The deliberately small API exposed to player-authored C# scripts.
/// Implementations are supplied by the scripting host.
/// </summary>
public interface IScriptApi
{
    /// <summary>Starts a hack against the named host and completes when the game operation finishes.</summary>
    Task<ScriptHackResult> HackAsync(string hostname);

    /// <summary>Writes a line to the script's output stream.</summary>
    void Print(string message);
}
