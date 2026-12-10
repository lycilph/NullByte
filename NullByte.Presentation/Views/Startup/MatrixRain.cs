namespace NullByte.Presentation.Views.Startup;

/// <summary>
/// Maintains the falling character streams used by the legacy NullByte Matrix rain.
/// The caller controls the frame cadence and rendering surface.
/// </summary>
internal sealed class MatrixRain(Random? random = null, int framesPerStep = 1, double streamDensity = 0.92)
{
    private const string Characters =
        "ｱｲｳｴｵｶｷｸｹｺｻｼｽｾｿﾀﾁﾂﾃﾄﾅﾆﾇﾈﾉ" +
        "αβγδεζηθλμπΩΨΣΔ" +
        "∑∆∇∞≈≠±⌘⌬" +
        "0123456789";
    private const int HeadIntensity = 160;
    private const int TailIntensity = 40;
    private const int StreamsPerColumn = 5;

    private readonly Random random = random ?? Random.Shared;
    private readonly int frameStep = Math.Max(1, framesPerStep);
    private readonly double density = Math.Clamp(streamDensity, 0, 1);
    private Column[] columns = [];
    private MatrixRainCell[][]? cachedFrame;
    private int width = -1;
    private int height = -1;
    private int frame;

    public IReadOnlyList<MatrixRainCell[]> RenderFrame(int width, int height)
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
            var streams = random.NextDouble() < density
                ? Enumerable.Range(0, StreamsPerColumn)
                    .Select(_ => new Stream(random.Next(-height, height), random.Next(5, 12)))
                    .ToArray()
                : Array.Empty<Stream>();

            columns[x] = new Column(streams);
        }
    }

    private void AdvanceStreams()
    {
        for (var x = 0; x < columns.Length; x++)
        {
            var column = columns[x];
            for (var index = 0; index < column.Streams.Length; index++)
            {
                var stream = column.Streams[index];
                var nextHead = stream.Head + 1;
                column.Streams[index] = nextHead - stream.Length >= height
                    ? new Stream(-random.Next(1, Math.Max(2, height)), random.Next(5, 12))
                    : stream with { Head = nextHead };
            }
        }

        cachedFrame = BuildFrame();
    }

    private MatrixRainCell[][] BuildFrame()
    {
        var cells = Enumerable.Range(0, height)
            .Select(_ => new MatrixRainCell[width])
            .ToArray();

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
                cells[y][x] = new MatrixRainCell(' ', 0);
        }

        for (var x = 0; x < columns.Length; x++)
        {
            foreach (var stream in columns[x].Streams)
            {
                for (var trail = 0; trail < stream.Length; trail++)
                {
                    var y = stream.Head - trail;
                    if (y < 0 || y >= height)
                        continue;

                    var fade = trail / (double)Math.Max(1, stream.Length - 1);
                    var intensity = (byte)Math.Round(HeadIntensity - (HeadIntensity - TailIntensity) * fade);
                    cells[y][x] = new MatrixRainCell(Characters[random.Next(Characters.Length)], intensity);
                }
            }
        }

        return cells;
    }

    private sealed record Column(Stream[] Streams);
    private sealed record Stream(int Head, int Length);
}

internal readonly record struct MatrixRainCell(char Character, byte Intensity);
