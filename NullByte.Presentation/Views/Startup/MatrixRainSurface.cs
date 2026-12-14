using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace NullByte.Presentation.Views.Startup;

/// <summary>
/// Draws the legacy Matrix rain as a lightweight WPF visual behind the startup content.
/// </summary>
internal sealed class MatrixRainSurface : FrameworkElement
{
    private static readonly TimeSpan refreshInterval = TimeSpan.FromMilliseconds(60);
    private static readonly Typeface typeface = new("Consolas");
    private const double fontSize = 15;
    private const double cellWidth = 12;
    private const double cellHeight = 19;

    private readonly MatrixRain rain = new();
    private readonly Dictionary<(char Character, byte Intensity, Color Accent), FormattedText> glyphCache = [];
    private readonly Dictionary<(byte Intensity, Color Accent), Brush> brushCache = [];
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

        var columns = Math.Max(1, (int)Math.Ceiling(ActualWidth / cellWidth));
        var rows = Math.Max(1, (int)Math.Ceiling(ActualHeight / cellHeight));
        var frame = rain.RenderFrame(columns, rows);
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var accentColor = (TryFindResource("AccentBrush") as SolidColorBrush)?.Color ?? Colors.LimeGreen;

        for (var y = 0; y < frame.Count; y++)
        {
            var cells = frame[y];
            for (var x = 0; x < cells.Length; x++)
            {
                var cell = cells[x];
                if (cell.Intensity == 0 || cell.Character == ' ')
                    continue;

                var key = (cell.Character, cell.Intensity, accentColor);
                if (!glyphCache.TryGetValue(key, out var glyph))
                {
                    var brushKey = (cell.Intensity, accentColor);
                    if (!brushCache.TryGetValue(brushKey, out var brush))
                    {
                        brush = new SolidColorBrush(Color.FromArgb(
                            cell.Intensity, accentColor.R, accentColor.G, accentColor.B));
                        brush.Freeze();
                        brushCache.Add(brushKey, brush);
                    }

                    glyph = new FormattedText(
                        cell.Character.ToString(),
                        CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight,
                        typeface,
                        fontSize,
                        brush,
                        pixelsPerDip);
                    glyphCache.Add(key, glyph);
                }

                drawingContext.DrawText(glyph, new Point(x * cellWidth, y * cellHeight));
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
        if (refreshTimer.Elapsed < refreshInterval)
            return;

        refreshTimer.Restart();
        InvalidateVisual();
    }
}
