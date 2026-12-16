namespace NullByte.ScriptApi;

/// <summary>Network discovery exposed as <c>nb.Network</c>.</summary>
public interface IScriptNetworkApi
{
    /// <summary>Returns the hostnames of the discovered neighbours of the target server.</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> ScanAsync(string hostname = "");
}
