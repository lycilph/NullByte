namespace NullByte.Scripting.Compilation;

internal sealed record ResolvedSource(string Path, string Source, IReadOnlyList<ScriptIncludeDirective> Directives);

/// <summary>The root script and everything it includes: dependencies first, each file once.</summary>
internal sealed record ScriptIncludeGraph(
    ResolvedSource Root,
    IReadOnlyList<ResolvedSource> Includes,
    IReadOnlyList<ScriptDiagnostic> Diagnostics)
{
    public bool HasErrors => Diagnostics.Any(d => d.Severity == ScriptDiagnosticSeverity.Error);
}

/// <summary>
/// Resolves <c>#include</c> directives recursively. Include sources are read
/// through an asynchronous provider (the scripting service reads them from
/// the virtual file system through Core queries).
/// </summary>
internal sealed class ScriptIncludeResolver(Func<string, Task<string?>> readSource)
{
    public const int MaxDepth = 8;

    public async Task<ScriptIncludeGraph> ResolveAsync(string rootPath, string rootSource, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rootPath);
        ArgumentNullException.ThrowIfNull(rootSource);

        var diagnostics = new List<ScriptDiagnostic>();
        var includes = new List<ResolvedSource>();
        var visited = new HashSet<string>(StringComparer.Ordinal) { rootPath };
        var stack = new List<string> { rootPath };

        var directives = await VisitAsync(rootPath, rootSource, stack, visited, includes, diagnostics, cancellationToken)
            .ConfigureAwait(false);
        return new ScriptIncludeGraph(new ResolvedSource(rootPath, rootSource, directives), includes, diagnostics);
    }

    private async Task<IReadOnlyList<ScriptIncludeDirective>> VisitAsync(
        string path,
        string source,
        List<string> stack,
        HashSet<string> visited,
        List<ResolvedSource> output,
        List<ScriptDiagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        var directives = ScriptIncludeScanner.Scan(source, path, diagnostics);

        foreach (var directive in directives)
        {
            ScriptDiagnostic Error(string id, string message)
                => new(id, message, ScriptDiagnosticSeverity.Error, directive.Line, directive.Column, path,
                    directive.EndLine, directive.EndColumn);

            if (!ScriptPath.TryNormalizeFile(directive.Path, out var target, out var pathError))
            {
                diagnostics.Add(Error("NB1004", $"Invalid include path '{directive.Path}': {pathError}"));
                continue;
            }

            var cycleStart = stack.IndexOf(target);
            if (cycleStart >= 0)
            {
                var chain = string.Join(" -> ", stack.Skip(cycleStart).Append(target));
                diagnostics.Add(Error("NB1002", $"Include cycle: {chain}"));
                continue;
            }

            if (visited.Contains(target))
                continue; // already included successfully: once is enough

            if (stack.Count > MaxDepth)
            {
                diagnostics.Add(Error("NB1003", $"Includes are nested too deeply (limit {MaxDepth}): '{target}'"));
                continue;
            }

            var text = await readSource(target).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (text is null)
            {
                diagnostics.Add(Error("NB1001", $"Include not found: '{target}'"));
                continue;
            }

            visited.Add(target);

            stack.Add(target);
            var childDirectives = await VisitAsync(target, text, stack, visited, output, diagnostics, cancellationToken)
                .ConfigureAwait(false);
            stack.RemoveAt(stack.Count - 1);

            output.Add(new ResolvedSource(target, text, childDirectives)); // after its own includes
        }

        return directives;
    }
}
