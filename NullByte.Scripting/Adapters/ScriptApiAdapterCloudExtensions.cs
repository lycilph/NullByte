using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal static class ScriptApiAdapterCloudExtensions
{
    /// <summary>
    /// Used RAM by server identity (rename-safe). Process RAM is only exposed when
    /// the script also has the process-inspection capability.
    /// </summary>
    public static double UsedRamOrZero(this ScriptApiAdapter core, Guid serverId)
    {
        if (!core.HasCapability("scripts.inspect"))
            return 0;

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
