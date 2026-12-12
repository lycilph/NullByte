using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace NullByte.Presentation.Views.Startup;

/// <summary>
/// Matrix rain as retained per-stream visuals: each stream's glyphs are drawn
/// into a <see cref="DrawingVisual"/> whose texture WPF can cache, and per
/// display frame only the visuals' transforms move. A stream's visual is
/// redrawn only when it respawns or its glyphs are re-rolled (staggered per
/// stream, keeping the original shimmering movement without replaying every
/// stream's draw calls on every frame).
/// </summary>
internal sealed class MatrixRainSurface : FrameworkElement
{
    private static readonly TimeSpan maxElapsed = TimeSpan.FromMilliseconds(250);
    private static readonly Typeface typeface = new("Consolas");
    private const double fontSize = 15;
    private const double cellWidth = 12;
    private const double cellHeight = 19;

    private readonly MatrixRainField field = new();
    private readonly List<DrawingVisual> streamVisuals = [];
    private readonly Dictionary<(char Character, byte Intensity), FormattedText> glyphCache = [];
    private readonly Dictionary<byte, Brush> brushCache = [];
    private readonly Stopwatch refreshTimer = new();
    private bool isRendering;
    private bool rebuildPending = true;
    private double cachedPixelsPerDip;

    public MatrixRainSurface()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    protected override int VisualChildrenCount => streamVisuals.Count;

    protected override Visual GetVisualChild(int index) => streamVisuals[index];

    private int ColumnCount => Math.Max(1, (int)Math.Ceiling(ActualWidth / cellWidth));
    private int RowCount => Math.Max(1, (int)Math.Ceiling(ActualHeight / cellHeight));

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (isRendering)
            return;

        isRendering = true;
        rebuildPending = true;
        refreshTimer.Restart();
        CompositionTarget.Rendering += OnRendering;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!isRendering)
            return;

        isRendering = false;
        CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var elapsed = refreshTimer.Elapsed;
        refreshTimer.Restart();

        EnsureLayout();
        if (streamVisuals.Count == 0 || elapsed <= TimeSpan.Zero)
            return;

        if (elapsed > maxElapsed)
            elapsed = maxElapsed;

        var advance = field.Advance(elapsed.TotalSeconds, RowCount);
        HashSet<MatrixRainStream>? redrawSet = null;
        if (advance.Respawned.Count > 0)
            redrawSet = [.. advance.Respawned];
        if (advance.GlyphsChanged.Count > 0)
        {
            redrawSet ??= [];
            redrawSet.UnionWith(advance.GlyphsChanged);
        }

        foreach (var stream in field.Streams)
        {
            if (redrawSet?.Contains(stream) == true)
                ReplaceVisual(stream);
            else
                SetStreamY(stream);
        }
    }

    private void EnsureLayout()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0)
            return;

        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (cachedPixelsPerDip != 0 && pixelsPerDip != cachedPixelsPerDip)
        {
            glyphCache.Clear();
            rebuildPending = true;
        }
        cachedPixelsPerDip = pixelsPerDip;

        var recreated = ColumnCount != field.Columns;
        if (recreated)
            field.Resize(ColumnCount, RowCount);

        if (rebuildPending || recreated || streamVisuals.Count != field.Streams.Count)
        {
            RebuildVisuals();
            rebuildPending = false;
        }
    }

    private void RebuildVisuals()
    {
        foreach (var visual in streamVisuals)
            RemoveVisualChild(visual);
        streamVisuals.Clear();

        foreach (var stream in field.Streams)
        {
            var visual = CreateVisual(stream);
            streamVisuals.Add(visual);
            AddVisualChild(visual);
        }
    }

    private void ReplaceVisual(MatrixRainStream stream)
    {
        var index = stream.Index;
        if ((uint)index >= (uint)streamVisuals.Count)
            return;

        RemoveVisualChild(streamVisuals[index]);
        var visual = CreateVisual(stream);
        streamVisuals[index] = visual;
        AddVisualChild(visual);
    }

    private void SetStreamY(MatrixRainStream stream)
    {
        if ((uint)stream.Index >= (uint)streamVisuals.Count)
            return;

        if (streamVisuals[stream.Index].Transform is TranslateTransform transform)
            transform.Y = stream.HeadYCells * cellHeight;
    }

    private DrawingVisual CreateVisual(MatrixRainStream stream)
    {
        var visual = new DrawingVisual
        {
            // DrawingVisual has no RenderTransform; Visual.Transform is its placement transform.
            Transform = new TranslateTransform(stream.Column * cellWidth, stream.HeadYCells * cellHeight)
        };
        using (var drawingContext = visual.RenderOpen())
        {
            var glyphs = stream.Glyphs;
            for (var trail = 0; trail < glyphs.Length; trail++)
                drawingContext.DrawText(GetGlyph(glyphs[trail]), new Point(0, -trail * cellHeight));
        }

        return visual;
    }

    private FormattedText GetGlyph(MatrixRainCell cell)
    {
        var key = (cell.Character, cell.Intensity);
        if (!glyphCache.TryGetValue(key, out var glyph))
        {
            if (!brushCache.TryGetValue(cell.Intensity, out var brush))
            {
                brush = new SolidColorBrush(Color.FromRgb(0, cell.Intensity, 0));
                brush.Freeze();
                brushCache.Add(cell.Intensity, brush);
            }

            glyph = new FormattedText(
                cell.Character.ToString(),
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                brush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            glyphCache.Add(key, glyph);
        }

        return glyph;
    }
}
