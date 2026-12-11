using NullByte.ScriptApi;
using NullByte.Scripting.Compilation;
using System.Reflection;
using System.Runtime.Loader;

namespace NullByte.Scripting.Runtime;

/// <summary>
/// Loads one compiled script into a collectible context and runs it to completion.
/// </summary>
internal sealed class ScriptRunner
{
    public async Task RunAsync(
        ScriptCompilation compilation,
        IScriptApi api,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? args = null)
    {
        ArgumentNullException.ThrowIfNull(compilation);
        ArgumentNullException.ThrowIfNull(api);
        cancellationToken.ThrowIfCancellationRequested();

        var loadContext = new ScriptLoadContext();
        try
        {
            await RunInstanceAsync(loadContext, compilation.Assembly, api, args?.ToArray() ?? []).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            loadContext.Unload();
        }
    }

    private static async Task RunInstanceAsync(
        ScriptLoadContext loadContext,
        byte[] assemblyBytes,
        IScriptApi api,
        string[] args)
    {
        using var stream = new MemoryStream(assemblyBytes, writable: false);
        var assembly = loadContext.LoadFromStream(stream);
        var scriptType = assembly.GetType(ScriptCompiler.ScriptTypeName)
            ?? throw new InvalidOperationException("The compiled script does not contain its generated entry point.");
        var instance = Activator.CreateInstance(scriptType)
            ?? throw new InvalidOperationException("The compiled script could not be instantiated.");
        var runMethod = scriptType.GetMethod("Run", BindingFlags.Instance | BindingFlags.Public)
            ?? throw new InvalidOperationException("The compiled script entry point could not be found.");

        var execution = runMethod.Invoke(instance, [api, args]) as Task
            ?? throw new InvalidOperationException("The compiled script entry point did not return a Task.");

        await execution.ConfigureAwait(false);
    }

    private sealed class ScriptLoadContext() : AssemblyLoadContext(
        $"NullByte.Script.{Guid.NewGuid():D}",
        isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var apiAssembly = typeof(IScriptApi).Assembly;
            return AssemblyName.ReferenceMatchesDefinition(assemblyName, apiAssembly.GetName())
                ? apiAssembly
                : null;
        }
    }
}
