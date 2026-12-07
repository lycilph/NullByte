namespace NullByte.Scripting;

/// <summary>
/// Compiles and executes player-authored C# scripts.
/// </summary>
public interface IScriptHost
{
    /// <summary>
    /// Compiles and runs one script. Every line the script prints is passed to <paramref name="output"/>,
    /// so concurrent runs never share an output stream. The callback runs on the script's execution
    /// thread, not the caller's, and must be thread-safe.
    /// </summary>
    /// <remarks>
    /// When the script ends for any reason, the operations it started are canceled.
    /// </remarks>
    Task RunAsync(string source, Action<string> output, CancellationToken cancellationToken = default);
}
