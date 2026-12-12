namespace NullByte.Presentation.Views.Startup;

/// <summary>
/// Pure simulation model for the Matrix rain: independent falling streams with
/// generated glyphs. The WPF surface turns streams into retained visuals and
/// moves them continuously; this model only advances stream positions over
/// elapsed time and reports which streams respawned or had their glyphs
/// re-rolled (and therefore need their visuals redrawn). Time is elapsed
/// seconds supplied by the caller, never a wall clock, so tests stay
/// deterministic.
/// </summary>
internal sealed class MatrixRainField(Random? random = null, int streamsPerColumn = 7, double streamDensity = 0.95)
{
    /// <summary>Fall speed in cells per second (one cell per 60 ms, as before).</summary>
    public const double CellsPerSecond = 1000.0 / 60;

    private readonly Random random = random ?? Random.Shared;
    private readonly int streamsPerColumn = Math.Max(1, streamsPerColumn);
    private readonly double density = Math.Clamp(streamDensity, 0, 1);
    private readonly List<MatrixRainStream> streams = [];

    public int Columns { get; private set; }
    public IReadOnlyList<MatrixRainStream> Streams => streams;

    /// <summary>
    /// (Re)creates the stream set for a new column count. Resizing with the
    /// same column count keeps the existing streams (and their positions).
    /// </summary>
    public void Resize(int columns, int rows)
    {
        if (columns <= 0 || rows <= 0)
        {
            Columns = 0;
            streams.Clear();
            return;
        }

        if (columns == Columns && streams.Count > 0)
            return;

        Columns = columns;
        streams.Clear();
        for (var column = 0; column < columns; column++)
        {
            for (var index = 0; index < streamsPerColumn; index++)
            {
                if (random.NextDouble() >= density)
                    continue;

                var stream = new MatrixRainStream(streams.Count, column);
                stream.Respawn(random, rows, initial: true);
                streams.Add(stream);
            }
        }
    }

    /// <summary>
    /// Moves every stream down by <paramref name="elapsedSeconds"/>. Streams
    /// whose tail has left the viewport respawn above it; other streams whose
    /// glyph timer elapsed get their characters re-rolled (the shimmer of the
    /// original per-frame redraw, staggered per stream so only a few streams
    /// redraw at any moment). Both sets are returned so the caller can redraw
    /// exactly those; the sets are disjoint.
    /// </summary>
    public MatrixRainAdvanceResult Advance(double elapsedSeconds, int viewportRows)
    {
        if (elapsedSeconds <= 0 || viewportRows <= 0 || streams.Count == 0)
            return new MatrixRainAdvanceResult([], []);

        List<MatrixRainStream>? respawned = null;
        List<MatrixRainStream>? glyphsChanged = null;
        var movement = elapsedSeconds * CellsPerSecond;
        foreach (var stream in streams)
        {
            stream.HeadYCells += movement;
            if (stream.HeadYCells - stream.Length >= viewportRows)
            {
                stream.Respawn(random, viewportRows, initial: false);
                (respawned ??= []).Add(stream);
                continue;
            }

            stream.SecondsUntilGlyphChange -= elapsedSeconds;
            if (stream.SecondsUntilGlyphChange <= 0)
            {
                stream.RerollGlyphs(random);
                (glyphsChanged ??= []).Add(stream);
            }
        }

        return new MatrixRainAdvanceResult(respawned ?? [], glyphsChanged ?? []);
    }
}

/// <summary>Streams needing a redraw after an advance: respawned ones and glyph-re-rolled ones.</summary>
internal readonly record struct MatrixRainAdvanceResult(
    IReadOnlyList<MatrixRainStream> Respawned,
    IReadOnlyList<MatrixRainStream> GlyphsChanged);

/// <summary>One falling glyph trail in one column. Glyphs are ordered head-first.</summary>
internal sealed class MatrixRainStream(int index, int column)
{
    public int Index { get; } = index;
    public int Column { get; } = column;
    public int Length { get; private set; }
    public MatrixRainCell[] Glyphs { get; private set; } = [];

    /// <summary>Continuous head position in cell units; may be negative (above the viewport) or fractional.</summary>
    public double HeadYCells { get; internal set; }

    /// <summary>Seconds until this stream's glyphs are re-rolled; staggered per stream at spawn.</summary>
    internal double SecondsUntilGlyphChange { get; set; }

    internal void Respawn(Random random, int rows, bool initial)
    {
        Length = random.Next(5, 12);
        Glyphs = new MatrixRainCell[Length];
        for (var trail = 0; trail < Length; trail++)
        {
            var fade = trail / (double)Math.Max(1, Length - 1);
            var intensity = (byte)Math.Round(HeadIntensity - (HeadIntensity - TailIntensity) * fade);
            Glyphs[trail] = new MatrixRainCell(Characters[(random.Next(Characters.Length))], intensity);
        }

        HeadYCells = initial
            ? random.Next(-rows, rows)
            : -random.Next(1, Math.Max(2, rows));
        SecondsUntilGlyphChange = NextGlyphChangeInterval(random);
    }

    /// <summary>Re-rolls every glyph character (intensities stay with their trail position) and restarts the timer.</summary>
    internal void RerollGlyphs(Random random)
    {
        for (var trail = 0; trail < Glyphs.Length; trail++)
            Glyphs[trail] = new MatrixRainCell(Characters[random.Next(Characters.Length)], Glyphs[trail].Intensity);

        SecondsUntilGlyphChange = NextGlyphChangeInterval(random);
    }

    private static double NextGlyphChangeInterval(Random random) => 0.04 + random.NextDouble() * 0.08;

    private const int HeadIntensity = 160;
    private const int TailIntensity = 40;
    private const string Characters =
        "ｱｲｳｴｵｶｷｸｹｸｵｶｷｸｹｺｻｼｽｾｿﾀﾁﾂﾃﾄﾅﾆﾇﾈﾉ" +
        "αβγδεζηθλμπΩΨΣΔ" +
        "∑∆∇∞≈≠±⌘⌬" +
        "0123456789";
}

internal readonly record struct MatrixRainCell(char Character, byte Intensity);
