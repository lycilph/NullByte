using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace NullByte.Views.Startup;

/// <summary>
/// Draws the legacy Matrix rain as a lightweight WPF visual behind the startup content.
/// </summary>
internal sealed class MatrixRainSurface : FrameworkElement
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(80);
    private static readonly Typeface Typeface = new(new FontFamily("Consolas"));
    private const double FontSize = 15;
    private const double CellWidth = 12;
    private const double CellHeight = 19;

    private readonly MatrixRain rain = new();
    private readonly Dictionary<(char Character, byte Intensity), FormattedText> glyphCache = [];
    private readonly Dictionary<byte, Brush> brushCache = [];
    private readonly Stopwatch refreshTimer = Stopwatch.StartNew();
    private bool isRendering;

    public MatrixRainSurface()
    {
        IsHitTestVisible = false;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        var columns = Math.Max(1, (int)Math.Ceiling(ActualWidth / CellWidth));
        var rows = Math.Max(1, (int)Math.Ceiling(ActualHeight / CellHeight));
        var frame = rain.RenderFrame(columns, rows);
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        for (var y = 0; y < frame.Count; y++)
        {
            var cells = frame[y];
            for (var x = 0; x < cells.Length; x++)
            {
                var cell = cells[x];
                if (cell.Intensity == 0 || cell.Character == ' ')
                    continue;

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
                        Typeface,
                        FontSize,
                        brush,
                        pixelsPerDip);
                    glyphCache.Add(key, glyph);
                }

                drawingContext.DrawText(glyph, new Point(x * CellWidth, y * CellHeight));
            }
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (isRendering)
            return;

        isRendering = true;
        CompositionTarget.Rendering += OnRendering;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!isRendering)
            return;

        CompositionTarget.Rendering -= OnRendering;
        isRendering = false;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (refreshTimer.Elapsed < RefreshInterval)
            return;

        refreshTimer.Restart();
        InvalidateVisual();
    }
}
