using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal static class ScriptApiAdapterCloudExtensions
{
    /// <summary>Used RAM by server identity (rename-safe), or 0 when no launcher is composed.</summary>
    public static double UsedRamOrZero(this ScriptApiAdapter core, Guid serverId)
    {
        try
        {
            return core.RequireLauncher().GetUsedRam(serverId);
        }
        catch (ScriptApiException)
        {
            return 0;
        }
    }
}
