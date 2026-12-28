using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

// Temporary compile-only implementations for script surfaces whose full
// behavior is completed in T4 (runtime/adapters). Scripts using these surfaces
// compile and measure RAM normally; invoking them reports a clear error.

internal sealed class UnsupportedScriptFilesApi : IScriptFilesApi
{
    public Task<IReadOnlyList<string>> ListAsync(string hostname = "") => Unsupported<IReadOnlyList<string>>();
    public Task<string?> ReadAsync(string filename, string hostname = "") => Unsupported<string?>();
    public Task<bool> WriteAsync(string filename, string content, string hostname = "") => Unsupported<bool>();
    public Task<bool> DeleteAsync(string filename, string hostname = "") => Unsupported<bool>();
    public Task<bool> MoveAsync(string sourceFilename, string destinationFilename, string hostname = "") => Unsupported<bool>();
    public Task<bool> CopyAsync(string sourceHostname, string destinationHostname, IReadOnlyList<string> files) => Unsupported<bool>();
    private static Task<T> Unsupported<T>() => throw new NotSupportedException("This script API surface is not available yet.");
}

internal sealed class UnsupportedScriptCloudApi : IScriptCloudApi
{
    public Task<IReadOnlyList<ScriptCloudServerInfo>> GetServersAsync() => Unsupported<IReadOnlyList<ScriptCloudServerInfo>>();
    public Task<ScriptCloudServerInfo?> GetServerAsync(string hostname) => Unsupported<ScriptCloudServerInfo?>();
    public Task<decimal?> GetServerCostAsync(int ram = 8) => Unsupported<decimal?>();
    public Task<decimal?> GetUpgradeCostAsync(string hostname) => Unsupported<decimal?>();
    public Task<ScriptCloudActionResult> PurchaseAsync(string hostname, int ram = 8) => Unsupported<ScriptCloudActionResult>();
    public Task<ScriptCloudActionResult> UpgradeAsync(string hostname) => Unsupported<ScriptCloudActionResult>();
    public Task<ScriptCloudActionResult> RenameAsync(string hostname, string newHostname) => Unsupported<ScriptCloudActionResult>();
    private static Task<T> Unsupported<T>() => throw new NotSupportedException("This script API surface is not available yet.");
}

internal sealed class UnsupportedScriptActivitiesApi : IScriptActivitiesApi
{
    public Task<ScriptActivityActionResult> WorkAsync(string company, string career = "") => Unsupported<ScriptActivityActionResult>();
    public Task<ScriptActivityActionResult> StudyAsync(string course, string university = "") => Unsupported<ScriptActivityActionResult>();
    public Task<ScriptActivityActionResult> TrainAsync(string skill, string gym = "") => Unsupported<ScriptActivityActionResult>();
    public Task<ScriptCrimeOutcome> CrimeAsync(string crime) => Unsupported<ScriptCrimeOutcome>();
    public Task<bool> StopAsync() => Unsupported<bool>();
    public Task<ScriptActivityStatus?> GetStatusAsync() => Unsupported<ScriptActivityStatus?>();
    public Task<int> GetSkillLevelAsync(string skill) => Unsupported<int>();
    public Task<double> GetCrimeChanceAsync(string crime) => Unsupported<double>();
    public Task<double> GetReputationAsync(string company) => Unsupported<double>();
    public Task<ScriptJobInfo?> GetJobAsync(string company) => Unsupported<ScriptJobInfo?>();
    public Task<IReadOnlyList<string>> GetCrimesAsync() => Unsupported<IReadOnlyList<string>>();
    public Task<IReadOnlyList<string>> GetCoursesAsync() => Unsupported<IReadOnlyList<string>>();
    public Task<IReadOnlyList<string>> GetCompaniesAsync() => Unsupported<IReadOnlyList<string>>();
    private static Task<T> Unsupported<T>() => throw new NotSupportedException("This script API surface is not available yet.");
}

internal sealed class UnsupportedScriptFactionsApi : IScriptFactionsApi
{
    public Task<IReadOnlyList<string>> GetFactionsAsync() => Unsupported<IReadOnlyList<string>>();
    public Task<IReadOnlyList<string>> GetInvitationsAsync() => Unsupported<IReadOnlyList<string>>();
    public Task<IReadOnlyList<string>> GetJoinedAsync() => Unsupported<IReadOnlyList<string>>();
    public Task<ScriptFactionInfo?> GetInfoAsync(string faction) => Unsupported<ScriptFactionInfo?>();
    public Task<double> GetReputationAsync(string faction) => Unsupported<double>();
    public Task<double> GetFavorAsync(string faction) => Unsupported<double>();
    private static Task<T> Unsupported<T>() => throw new NotSupportedException("This script API surface is not available yet.");
}

internal sealed class UnsupportedScriptAugmentationsApi : IScriptAugmentationsApi
{
    public Task<IReadOnlyList<string>> GetAugmentationsAsync() => Unsupported<IReadOnlyList<string>>();
    public Task<IReadOnlyList<string>> GetInstalledAsync() => Unsupported<IReadOnlyList<string>>();
    public Task<IReadOnlyList<string>> GetQueuedAsync() => Unsupported<IReadOnlyList<string>>();
    public Task<IReadOnlyList<string>> GetOfferedAsync(string faction) => Unsupported<IReadOnlyList<string>>();
    public Task<ScriptAugmentationInfo?> GetInfoAsync(string augmentation) => Unsupported<ScriptAugmentationInfo?>();
    public Task<decimal> GetPriceAsync(string augmentation) => Unsupported<decimal>();
    public Task<double> GetReputationRequirementAsync(string augmentation) => Unsupported<double>();
    public Task<int> GetInstallCountAsync() => Unsupported<int>();
    private static Task<T> Unsupported<T>() => throw new NotSupportedException("This script API surface is not available yet.");
}

internal sealed class UnsupportedScriptProcessApi : IScriptProcessApi
{
    public Task<int> RunAsync(string filename, params string[] args) => Unsupported<int>();
    public Task<int> ExecAsync(string filename, string hostname, params string[] args) => Unsupported<int>();
    public Task<IReadOnlyList<ScriptProcessInfo>> PsAsync(string hostname = "") => Unsupported<IReadOnlyList<ScriptProcessInfo>>();
    public bool Kill(int pid) => throw new NotSupportedException("This script API surface is not available yet.");
    public int KillAll() => throw new NotSupportedException("This script API surface is not available yet.");
    public Task<bool> ScriptRunningAsync(string filename, string hostname = "") => Unsupported<bool>();
    public Task<double> GetScriptRamAsync(string filename, string hostname = "") => Unsupported<double>();
    private static Task<T> Unsupported<T>() => throw new NotSupportedException("This script API surface is not available yet.");
}
