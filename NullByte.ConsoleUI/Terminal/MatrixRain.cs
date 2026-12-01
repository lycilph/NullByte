namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// A row of Matrix rain characters and their per-character green intensity.
/// </summary>
internal sealed record MatrixRainRow(string Characters, string Intensities);

/// <summary>
/// Maintains a field of falling character streams. The caller controls the frame cadence.
/// </summary>
internal sealed class MatrixRain(Random? random = null, int framesPerStep = 1, double streamDensity = 0.82)
{
    private const string Characters =
        "ｱｲｳｴｵｶｷｸｹｺｻｼｽｾｿﾀﾁﾂﾃﾄﾅﾆﾇﾈﾉ" +
        "αβγδεζηθλμπΩΨΣΔ" +
        "∑∆∇∞≈≠±⌘⌬" +
        "0123456789";
    private const int HeadIntensity = 160;
    private const int TailIntensity = 40;
    private const int StreamsPerColumn = 3;

    private readonly Random random = random ?? Random.Shared;
    private readonly int frameStep = Math.Max(1, framesPerStep);
    private readonly double density = Math.Clamp(streamDensity, 0, 1);
    private Column[] columns = [];
    private MatrixRainRow[]? cachedFrame;
    private int width = -1;
    private int height = -1;
    private int frame;

    public IReadOnlyList<MatrixRainRow> RenderFrame(int width, int height)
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
            var active = random.NextDouble() < density;
            var streams = active
                ? Enumerable.Range(0, StreamsPerColumn)
                    .Select(_ => new Stream(random.Next(height), random.Next(5, 12)))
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
            for (var i = 0; i < column.Streams.Length; i++)
            {
                var stream = column.Streams[i];
                var nextHead = stream.Head + 1;
                column.Streams[i] = nextHead - stream.Length >= height
                    ? new Stream(-random.Next(1, Math.Max(2, height)), random.Next(5, 12))
                    : stream with { Head = nextHead };
            }
        }

        cachedFrame = BuildFrame();
    }

    private MatrixRainRow[] BuildFrame()
    {
        var characters = Enumerable.Range(0, height)
            .Select(_ => Enumerable.Repeat(' ', width).ToArray())
            .ToArray();
        var intensities = Enumerable.Range(0, height)
            .Select(_ => new char[width])
            .ToArray();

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
                    var intensity = (char)Math.Round(HeadIntensity - (HeadIntensity - TailIntensity) * fade);
                    characters[y][x] = Characters[random.Next(Characters.Length)];
                    intensities[y][x] = intensity;
                }
            }
        }

        return Enumerable.Range(0, height)
            .Select(row => new MatrixRainRow(new string(characters[row]), new string(intensities[row])))
            .ToArray();
    }

    private sealed record Column(Stream[] Streams);

    private sealed record Stream(int Head, int Length);
}
