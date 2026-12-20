using NullByte.ScriptApi;
using System.Reflection;
using System.Runtime.Loader;

namespace NullByte.Scripting.Compilation;

internal static class ScriptAssemblyLoader
{
    public static async Task RunAsync(byte[] assemblyBytes, IScriptApi api)
    {
        var loadContext = new ScriptLoadContext();
        try
        {
            using var stream = new MemoryStream(assemblyBytes, writable: false);
            var assembly = loadContext.LoadFromStream(stream);
            var scriptType = assembly.GetType(ScriptCompiler.ScriptTypeName)
                ?? throw new InvalidOperationException("The compiled script does not contain its entry point type.");
            var runMethod = scriptType.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)
                ?? throw new InvalidOperationException("The compiled script does not contain its entry point method.");
            var execution = runMethod.Invoke(null, [api]) as Task
                ?? throw new InvalidOperationException("The compiled script entry point did not return a Task.");
            await execution.ConfigureAwait(false);
        }
        finally
        {
            loadContext.Unload();
        }
    }

    private sealed class ScriptLoadContext()
        : AssemblyLoadContext($"NullByte.Script.{Guid.NewGuid():N}", isCollectible: true)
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
