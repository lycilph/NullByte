namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// Maintains a deterministic-in-tests field of falling character streams.
/// The caller controls the frame cadence; streams advance every few rendered frames.
/// </summary>
internal sealed class MatrixRain(Random? random = null, int framesPerStep = 6)
{
    private const double StreamDensity = 0.32;
    private const string Characters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    private readonly Random random = random ?? Random.Shared;
    private readonly int frameStep = Math.Max(1, framesPerStep);
    private Column[] columns = [];
    private string[]? cachedFrame;
    private int width = -1;
    private int height = -1;
    private int frame;

    public IReadOnlyList<string> RenderFrame(int width, int height)
    {
        if (width <= 0 || height <= 0)
            return [];

        EnsureSize(width, height);

        if (++frame % frameStep == 0)
            AdvanceStreams();

        return cachedFrame ??= BuildFrame();
    }

    private void EnsureSize(int newWidth, int newHeight)
    {
        if (newWidth == width && newHeight == height)
            return;

        width = newWidth;
        height = newHeight;
        frame = 0;
        cachedFrame = null;
        columns = new Column[width];

        for (var x = 0; x < width; x++)
        {
            var active = random.NextDouble() < StreamDensity;
            var length = random.Next(4, 10);
            columns[x] = new Column(active, random.Next(height), length);
        }
    }

    private void AdvanceStreams()
    {
        for (var x = 0; x < columns.Length; x++)
        {
            var column = columns[x];
            if (!column.Active)
                continue;

            var nextHead = column.Head + 1;
            columns[x] = nextHead - column.Length >= height
                ? column with { Head = -random.Next(1, Math.Max(2, height)), Length = random.Next(4, 10) }
                : column with { Head = nextHead };
        }

        cachedFrame = BuildFrame();
    }

    private string[] BuildFrame()
    {
        var rows = Enumerable.Range(0, height)
            .Select(_ => Enumerable.Repeat(' ', width).ToArray())
            .ToArray();

        for (var x = 0; x < columns.Length; x++)
        {
            var column = columns[x];
            if (!column.Active)
                continue;

            for (var trail = 0; trail < column.Length; trail++)
            {
                var y = column.Head - trail;
                if (y >= 0 && y < height)
                    rows[y][x] = Characters[random.Next(Characters.Length)];
            }
        }

        return rows.Select(row => new string(row)).ToArray();
    }

    private sealed record Column(bool Active, int Head, int Length);
}
