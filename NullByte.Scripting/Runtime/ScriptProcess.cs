using NullByte.Core.Scripting;

namespace NullByte.Scripting.Runtime;

/// <summary>One launched script process and its reservation/lifetime state.</summary>
internal sealed class ScriptProcess(
    int pid,
    string filename,
    Guid hostServerId,
    string hostname,
    IReadOnlyList<string> args,
    int threads,
    double ramCost)
{
    public int Pid { get; } = pid;
    public string Filename { get; } = filename;
    public Guid HostServerId { get; } = hostServerId;
    public string Hostname { get; } = hostname;
    public IReadOnlyList<string> Args { get; } = args;
    public int Threads { get; } = threads;

    /// <summary>Total reserved RAM (static cost × threads), released when the process leaves Running.</summary>
    public double RamCost { get; } = ramCost;

    public ScriptProcessState State { get; set; } = ScriptProcessState.Running;
    public Exception? Failure { get; set; }
    public CancellationTokenSource Cancellation { get; } = new();
    public Task? Execution { get; set; }

    public ScriptProcessInfo Info => new(
        Pid, Filename, Args.ToArray(), Threads, Hostname, State, RamCost);
}
