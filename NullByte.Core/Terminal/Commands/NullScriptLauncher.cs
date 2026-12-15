using NullByte.Core.Scripting;

namespace NullByte.Core.Terminal.Commands;

/// <summary>Script-launching port used when no scripting host is composed.</summary>
internal sealed class NullScriptLauncher : IScriptLauncher
{
    public static readonly NullScriptLauncher Instance = new();

    public const string UnavailableMessage = "Scripting is not available in this session.";

    public event Action<ScriptProcessInfo>? ProcessStarted { add { } remove { } }
    public event Action<ScriptProcessInfo>? ProcessCompleted { add { } remove { } }
    public event Action<ScriptProcessInfo, Exception>? ProcessFailed { add { } remove { } }
    public event Action<ScriptProcessInfo>? ProcessKilled { add { } remove { } }
    public event Action<ScriptProcessInfo>? ProcessTerminated { add { } remove { } }
    public event Action<int, string>? ProcessOutput { add { } remove { } }

    public Task<ScriptStartResult> StartAsync(string hostname, string filename, IReadOnlyList<string> args, int threads, CancellationToken cancellationToken = default) =>
        Task.FromResult(ScriptStartResult.Failure(UnavailableMessage));

    public Task<ScriptRamResult> MeasureRamAsync(string hostname, string filename, CancellationToken cancellationToken = default) =>
        Task.FromResult(ScriptRamResult.Failure(UnavailableMessage));

    public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) => [];

    public bool Kill(int pid) => false;

    public int KillAll() => 0;

    public bool ScriptRunning(string filename, string hostname) => false;

    public Task<double> GetScriptRamAsync(string filename, string hostname, CancellationToken cancellationToken = default) =>
        Task.FromResult(0d);

    public double GetUsedRam(string hostname) => 0;

    public double GetUsedRam(Guid serverId) => 0;
}
