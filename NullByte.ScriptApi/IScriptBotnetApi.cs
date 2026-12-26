namespace NullByte.ScriptApi;

/// <summary>
/// Botnet operations exposed to scripts as <c>nb.Botnet</c>. Nodes are addressed by zero-based index.
/// Command rejections throw <see cref="ScriptApiException"/>.
/// </summary>
public interface IScriptBotnetApi
{
    Task<ScriptBotnetInfo> GetStateAsync();

    Task<ScriptBotnetPurchase> PurchaseNodeAsync();

    Task<ScriptBotnetPurchase> UpgradeLevelAsync(int nodeIndex);

    Task<ScriptBotnetPurchase> UpgradeRamAsync(int nodeIndex);

    Task<ScriptBotnetPurchase> UpgradeCoresAsync(int nodeIndex);
}
