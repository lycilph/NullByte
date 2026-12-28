using NullByte.ScriptApi;
using System.Reflection;
using System.Runtime.Loader;

namespace NullByte.Scripting.Compilation;

/// <summary>
/// Loads one compiled script into a collectible context, runs it to completion and unloads
/// the context afterwards. Only <c>NullByte.ScriptApi</c> is shared from the host.
/// </summary>
internal static class ScriptAssemblyLoader
{
    public static async Task RunAsync(
        byte[] assemblyBytes,
        IScriptApi api,
        IReadOnlyList<string>? args = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assemblyBytes);
        ArgumentNullException.ThrowIfNull(api);
        cancellationToken.ThrowIfCancellationRequested();

        var loadContext = new ScriptLoadContext();
        try
        {
            using var stream = new MemoryStream(assemblyBytes, writable: false);
            var assembly = loadContext.LoadFromStream(stream);
            var scriptType = assembly.GetType(ScriptCompiler.ScriptTypeName)
                ?? throw new InvalidOperationException("The compiled script does not contain its generated entry point.");
            var instance = Activator.CreateInstance(scriptType)
                ?? throw new InvalidOperationException("The compiled script could not be instantiated.");
            var runMethod = scriptType.GetMethod("Run", BindingFlags.Instance | BindingFlags.Public)
                ?? throw new InvalidOperationException("The compiled script entry point could not be found.");
            var execution = runMethod.Invoke(instance, [api, args?.ToArray() ?? []]) as Task
                ?? throw new InvalidOperationException("The compiled script entry point did not return a Task.");
            await execution.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            loadContext.Unload();
        }
    }

    private sealed class ScriptLoadContext()
        : AssemblyLoadContext($"NullByte.Script.{Guid.NewGuid():D}", isCollectible: true)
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
