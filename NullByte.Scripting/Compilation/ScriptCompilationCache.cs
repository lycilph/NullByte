using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace NullByte.Scripting.Compilation;

/// <summary>
/// Caches compilation results by the SHA-256 hash of the script source, so unchanged scripts
/// are compiled once. Edited source gets a new key, so entries never need invalidating.
/// </summary>
internal sealed class ScriptCompilationCache
{
    private const int MaxEntries = 64;
    private const string FileName = "script.cs";

    private readonly ConcurrentDictionary<string, Lazy<ScriptCompilation>> entries = new(StringComparer.Ordinal);

    public ScriptCompilation GetOrCompile(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));

        // Crude size limit: every edited version of a script adds an entry.
        if (entries.Count >= MaxEntries && !entries.ContainsKey(key))
            entries.Clear();

        // Lazy makes simultaneous runs of the same script share one compilation.
        return entries.GetOrAdd(
            key,
            static (_, text) => new Lazy<ScriptCompilation>(() => ScriptCompiler.Compile(text, FileName)),
            source).Value;
    }
}
