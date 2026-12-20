namespace NullByte.Presentation.Startup;

public enum BootLineKind
{
    Detail,
    Status,
    Ready
}

public sealed record BootLine(TimeSpan AppearsAt, string Text, BootLineKind Kind = BootLineKind.Detail);

public sealed class BootSequence
{
    private static readonly TimeSpan DefaultDuration = TimeSpan.FromSeconds(4.65);

    private static readonly BootLine[] DefaultLines =
    [
        new(TimeSpan.FromSeconds(0.00), "NULLBYTE COLD BOOT // NB-0001 INITIALIZATION"),
        new(TimeSpan.FromSeconds(0.18), "BIOS 4.7.2 .............................. VERIFIED"),
        new(TimeSpan.FromSeconds(0.46), "POST memory check 0x00000000-0x3FFFFFFF (2048 MB)"),
        new(TimeSpan.FromSeconds(0.78), "MEMORY INTEGRITY ........................ [ OK ]", BootLineKind.Status),
        new(TimeSpan.FromSeconds(1.04), "Loading kernel image /boot/nb-kernel-7.4"),
        new(TimeSpan.FromSeconds(1.34), "KERNEL IMAGE ............................ [ OK ]", BootLineKind.Status),
        new(TimeSpan.FromSeconds(1.60), "Mounting root filesystem (read-only)"),
        new(TimeSpan.FromSeconds(1.88), "FILESYSTEM.VFS .......................... [ OK ]", BootLineKind.Status),
        new(TimeSpan.FromSeconds(2.12), "Starting SYSTEM supervisor"),
        new(TimeSpan.FromSeconds(2.36), "SYSTEM: diagnostic channel open"),
        new(TimeSpan.FromSeconds(2.58), "Loading module network.stack"),
        new(TimeSpan.FromSeconds(2.82), "NETWORK.STACK ........................... [ OK ]", BootLineKind.Status),
        new(TimeSpan.FromSeconds(3.02), "Loading module operations.sched"),
        new(TimeSpan.FromSeconds(3.26), "OPERATIONS.SCHED ........................ [ OK ]", BootLineKind.Status),
        new(TimeSpan.FromSeconds(3.46), "Allocating NB-0001 runtime context"),
        new(TimeSpan.FromSeconds(3.68), "Handshake SYSTEM <-> NB-0001"),
        new(TimeSpan.FromSeconds(3.90), "SYSTEM: NB-0001 runtime accepted", BootLineKind.Status),
        new(TimeSpan.FromSeconds(4.12), "NB-0001 READY", BootLineKind.Ready)
    ];

    private readonly IReadOnlyList<BootLine> lines;
    private readonly TimeSpan duration;
    private int nextLineIndex;
    private double progress;

    public BootSequence(IEnumerable<BootLine> lines, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (duration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration), "Duration must be positive.");

        var materialized = lines.OrderBy(line => line.AppearsAt).ToArray();
        foreach (var line in materialized)
        {
            ArgumentNullException.ThrowIfNull(line);
            if (line.AppearsAt < TimeSpan.Zero || line.AppearsAt > duration)
                throw new ArgumentOutOfRangeException(nameof(lines), "Line times must fall within the sequence duration.");
        }

        this.lines = materialized;
        this.duration = duration;
    }

    public IReadOnlyList<BootLine> Lines => lines;

    public TimeSpan Duration => duration;

    public double Progress => progress;

    public bool IsComplete { get; private set; }

    public IReadOnlyList<BootLine> Advance(TimeSpan elapsed)
    {
        if (IsComplete)
            return [];

        if (elapsed < TimeSpan.Zero)
            elapsed = TimeSpan.Zero;
        if (elapsed > duration)
            elapsed = duration;

        progress = elapsed.TotalMilliseconds / duration.TotalMilliseconds;

        var revealed = new List<BootLine>();
        while (nextLineIndex < lines.Count && lines[nextLineIndex].AppearsAt <= elapsed)
        {
            revealed.Add(lines[nextLineIndex]);
            nextLineIndex++;
        }

        if (elapsed >= duration)
            IsComplete = true;

        return revealed;
    }

    public void Skip()
    {
        if (IsComplete)
            return;

        progress = 1d;
        IsComplete = true;
    }

    public static BootSequence CreateDefault() => new(DefaultLines, DefaultDuration);
}
