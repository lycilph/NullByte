namespace NullByte.ScriptApi;

/// <summary>
/// The deliberately small API exposed to player-authored C# scripts.
/// Implementations are supplied by the scripting host.
/// </summary>
public interface IScriptApi
{
    /// <summary>
    /// Starts a hack against the named host and completes when the game operation finishes.
    /// Throws <see cref="ScriptApiException"/> when the game rejects or fails the hack (for example
    /// <c>server-not-found</c>) and <see cref="OperationCanceledException"/> when the operation is canceled.
    /// </summary>
    Task<ScriptHackResult> HackAsync(string hostname);

    /// <summary>Writes a line to the output of this script run.</summary>
    void Print(string message);
}
