namespace NullByte.ScriptApi;

/// <summary>
/// Thrown to a script when the game rejects or fails an API call, for example because the
/// named server does not exist. Scripts can catch it and branch on <see cref="Code"/>.
/// </summary>
public sealed class ScriptApiException(string code, string message) : Exception(message)
{
    /// <summary>A stable, machine-readable reason such as <c>server-not-found</c>.</summary>
    public string Code { get; } = code;
}
