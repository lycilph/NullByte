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
    double ramCost,
    IReadOnlyList<int>? ancestorPids = null)
{
    public int Pid { get; } = pid;
    public string Filename { get; } = filename;
    public Guid HostServerId { get; } = hostServerId;
    public string Hostname { get; } = hostname;
    public IReadOnlyList<string> Args { get; } = args;
    public int Threads { get; } = threads;

    /// <summary>
    /// PIDs of the scripts that (transitively) launched this process, nearest last; empty when the
    /// player launched it. Kept even after those ancestors have finished.
    /// </summary>
    public IReadOnlyList<int> AncestorPids { get; } = ancestorPids ?? Array.Empty<int>();

    /// <summary>Total reserved RAM (static cost × threads), retained until execution and cancellation cleanup finish.</summary>
    public double RamCost { get; } = ramCost;

    private int state = (int)ScriptProcessState.Running;

    public ScriptProcessState State => (ScriptProcessState)Volatile.Read(ref state);

    public bool TrySetState(ScriptProcessState expected, ScriptProcessState next) =>
        Interlocked.CompareExchange(ref state, (int)next, (int)expected) == (int)expected;
    public Exception? Failure { get; set; }
    public CancellationTokenSource Cancellation { get; } = new();

    private Task? execution;
    public Task? Execution
    {
        get => Volatile.Read(ref execution);
        set => Volatile.Write(ref execution, value);
    }

    public ScriptProcessInfo Info => new(
        Pid, Filename, Args, Threads, Hostname, State, RamCost);
}
