namespace NullByte.Scripting;

/// <summary>
/// Compiles and executes player-authored C# scripts.
/// </summary>
public interface IScriptHost
{
    event Action<string>? OutputProduced;

    Task RunAsync(string source, CancellationToken cancellationToken = default);
}
