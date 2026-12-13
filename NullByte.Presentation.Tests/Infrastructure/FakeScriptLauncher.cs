using NullByte.Core.Scripting;

namespace NullByte.Presentation.Tests.Infrastructure;

/// <summary>
/// In-memory IScriptLauncher fake with configurable start/measure results,
/// recorded calls, and raisable process events.
/// </summary>
internal sealed class FakeScriptLauncher : IScriptLauncher
{
    public ScriptStartResult StartResult { get; set; } = ScriptStartResult.Success(42);

    public ScriptRamResult MeasureResult { get; set; } = ScriptRamResult.Success(
        1.6, breakdown: [new ScriptRamComponentInfo("Base script cost", 1.6)]);

    public double UsedRamGb { get; set; } = 2.0;

    public List<(string Hostname, string Filename, int Threads, string Args)> StartCalls { get; } = [];

    public List<(string Hostname, string Filename)> MeasureCalls { get; } = [];

    public List<(string Hostname, string Filename, string SourceText)> MeasureBufferCalls { get; } = [];

    public Func<string, Task<ScriptRamResult>>? MeasureBufferAsyncHandler { get; set; }

    public List<int> KillCalls { get; } = [];

    /// <summary>Processes the fake reports as running (the editor reconciles its Run/Stop state from this list).</summary>
    public List<ScriptProcessInfo> RunningProcesses { get; } = [];

    /// <summary>When true, started processes finish before StartAsync returns (fast-completion race).</summary>
    public bool SimulateImmediateCompletion { get; set; }

    public event Action<ScriptProcessInfo>? ProcessStarted;

    public event Action<ScriptProcessInfo>? ProcessCompleted;

    public event Action<ScriptProcessInfo, Exception>? ProcessFailed;

    public event Action<ScriptProcessInfo>? ProcessKilled;

    public event Action<ScriptProcessInfo>? ProcessTerminated;

    public event Action<int, string>? ProcessOutput;

    public Task<ScriptStartResult> StartAsync(
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        CancellationToken cancellationToken = default)
    {
        StartCalls.Add((hostname, filename, threads, string.Join(" ", args)));
        if (StartResult.Succeeded && !SimulateImmediateCompletion)
        {
            RunningProcesses.Add(new ScriptProcessInfo(
                StartResult.Pid, filename, args.ToList(), threads, hostname,
                ScriptProcessState.Running, 1.6));
        }
        return Task.FromResult(StartResult);
    }

    public Task<ScriptRamResult> MeasureRamAsync(
        string hostname,
        string filename,
        CancellationToken cancellationToken = default)
    {
        MeasureCalls.Add((hostname, filename));
        return Task.FromResult(MeasureResult);
    }

    public Task<ScriptRamResult> MeasureRamAsync(
        string hostname,
        string filename,
        string sourceText,
        CancellationToken cancellationToken = default)
    {
        MeasureCalls.Add((hostname, filename));
        MeasureBufferCalls.Add((hostname, filename, sourceText));
        return MeasureBufferAsyncHandler?.Invoke(sourceText) ?? Task.FromResult(MeasureResult);
    }

    public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) =>
        RunningProcesses.Where(process => process.Hostname == hostname).ToList();

    public bool Kill(int pid)
    {
        KillCalls.Add(pid);
        return true;
    }

    public int KillAll() => 0;

    public bool ScriptRunning(string filename, string hostname) => false;

    public Task<double> GetScriptRamAsync(string filename, string hostname, CancellationToken cancellationToken = default) =>
        Task.FromResult(MeasureResult.RamCost);

    public double GetUsedRam(string hostname) => UsedRamGb;

    public double GetUsedRam(Guid serverId) => UsedRamGb;

    public void RaiseStarted(ScriptProcessInfo info) => ProcessStarted?.Invoke(info);

    public void RaiseCompleted(ScriptProcessInfo info) => ProcessCompleted?.Invoke(info);

    public void RaiseFailed(ScriptProcessInfo info, Exception exception) => ProcessFailed?.Invoke(info, exception);

    public void RaiseKilled(ScriptProcessInfo info) => ProcessKilled?.Invoke(info);

    public void RaiseTerminated(ScriptProcessInfo info) => ProcessTerminated?.Invoke(info);

    public void RaiseOutput(int pid, string line) => ProcessOutput?.Invoke(pid, line);
}
