using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace NullByte.Scripting.Compilation;

/// <summary>
/// Caches compilation results by the SHA-256 hash of the root script, every resolved
/// include's path and content, and the compiler settings. Edited root or include sources
/// produce a new key, so a stale compilation is never served. Simultaneous calls for the
/// same inputs share one compilation.
/// </summary>
internal sealed class ScriptCompilationCache
{
    private const int MaxEntries = 64;

    // Bump when compiler options, language version or metadata references change so old
    // entries in a long-lived process cannot be reused with the new settings.
    private const string CompilerSettingsFingerprint = "script-compilation-settings-v1";

    private readonly ScriptCompiler compiler;
    private readonly ConcurrentDictionary<string, Lazy<Task<ScriptCompilation>>> entries = new(StringComparer.Ordinal);

    public ScriptCompilationCache()
        : this(new ScriptCompiler())
    {
    }

    internal ScriptCompilationCache(ScriptCompiler compiler)
    {
        ArgumentNullException.ThrowIfNull(compiler);
        this.compiler = compiler;
    }

    public async Task<ScriptCompilation> GetOrCompileAsync(
        string source,
        string filename = "script.cs",
        Func<string, Task<string?>>? readInclude = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);

        readInclude ??= static _ => Task.FromResult<string?>(null);
        cancellationToken.ThrowIfCancellationRequested();
        var graph = await new ScriptIncludeResolver(readInclude).ResolveAsync(filename, source, cancellationToken)
            .ConfigureAwait(false);
        if (graph.HasErrors)
            return new ScriptCompilation([], graph.Diagnostics, 0, []);

        var key = ComputeKey(filename, source, graph);
        // Simple bounded retention: every edited graph adds an entry, so drop old ones
        // occasionally rather than growing without bound in a long-lived session.
        if (entries.Count >= MaxEntries && !entries.ContainsKey(key))
            entries.Clear();

        var lazy = entries.GetOrAdd(
            key,
            _ => new Lazy<Task<ScriptCompilation>>(
                () => Task.Run(
                    () => compiler.CompileResolved(source, filename, graph),
                    CancellationToken.None),
                LazyThreadSafetyMode.ExecutionAndPublication));

        try
        {
            return await lazy.Value.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            if (entries.TryGetValue(key, out var current) && ReferenceEquals(current, lazy))
                entries.TryRemove(key, out _);
            throw;
        }
    }

    private static string ComputeKey(string filename, string source, ScriptIncludeGraph graph)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        Append(hash, "settings", CompilerSettingsFingerprint);
        Append(hash, "root-path", filename);
        Append(hash, "root-source", source);
        foreach (var include in graph.Includes)
        {
            Append(hash, "include-path", include.Path);
            Append(hash, "include-source", include.Source);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static void Append(IncrementalHash hash, string tag, string value)
    {
        hash.AppendData(Encoding.UTF8.GetBytes($"{tag}:{value.Length}:"));
        hash.AppendData(Encoding.UTF8.GetBytes(value));
    }
}
