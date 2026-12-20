using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace NullByte.Presentation.Startup;

public sealed class MatrixRainElement : FrameworkElement
{
    private const string GlyphAlphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ$+-*/=%<>#&@_";
    private const double CellWidth = 16d;
    private const double CellHeight = 19d;
    private const double GlyphFontSize = 15d;
    private const int TrailBrushCount = 16;
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(33);
    private static readonly TimeSpan MaxFrameDelta = TimeSpan.FromMilliseconds(100);
    private static readonly Typeface GlyphTypeface = new(
        new FontFamily("Consolas"),
        FontStyles.Normal,
        FontWeights.Bold,
        FontStretches.Normal);
    private static readonly Brush HeadBrush = CreateFrozenBrush(Color.FromRgb(214, 255, 226));
    private static readonly Brush[] TrailBrushes = CreateTrailBrushes();

    private readonly Random random = new();
    private readonly List<RainColumn> columns = [];
    private TimeSpan? lastRenderTime;
    private TimeSpan nextFrameTime;
    private double fieldWidth;
    private double fieldHeight;
    private bool isRunning;

    public MatrixRainElement()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
    }

    public void Start()
    {
        if (isRunning)
            return;

        isRunning = true;
        lastRenderTime = null;
        nextFrameTime = TimeSpan.Zero;
        CompositionTarget.Rendering += OnRendering;
        InvalidateVisual();
    }

    public void Stop()
    {
        if (!isRunning)
            return;

        isRunning = false;
        CompositionTarget.Rendering -= OnRendering;
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        var size = sizeInfo.NewSize;
        if (size.Width <= 0d || size.Height <= 0d)
            return;

        if (Math.Abs(size.Width - fieldWidth) < 0.5d && Math.Abs(size.Height - fieldHeight) < 0.5d)
            return;

        fieldWidth = size.Width;
        fieldHeight = size.Height;
        InitializeColumns();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        drawingContext.DrawRectangle(
            Brushes.Black,
            null,
            new Rect(0d, 0d, Math.Max(0d, fieldWidth), Math.Max(0d, fieldHeight)));

        if (columns.Count == 0)
            return;

        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
        {
            var x = columnIndex * CellWidth;
            if (x >= fieldWidth)
                break;

            var column = columns[columnIndex];
            for (var depth = 0; depth < column.TrailLength; depth++)
            {
                var y = (column.HeadRow - depth) * CellHeight;
                if (y >= fieldHeight)
                    continue;
                if (y + CellHeight < 0d)
                    break;

                var brush = depth == 0
                    ? HeadBrush
                    : TrailBrushes[GetTrailBrushIndex(depth, column.TrailLength)];
                var text = new FormattedText(
                    column.Glyphs[depth].ToString(),
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    GlyphTypeface,
                    GlyphFontSize,
                    brush,
                    pixelsPerDip);
                drawingContext.DrawText(text, new Point(x + ((CellWidth - text.Width) * 0.5d), y));
            }
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (!isRunning || e is not RenderingEventArgs args)
            return;

        var now = args.RenderingTime;
        if (lastRenderTime is null)
        {
            lastRenderTime = now;
            nextFrameTime = now + FrameInterval;
            InvalidateVisual();
            return;
        }

        if (now < nextFrameTime)
            return;

        var delta = now - lastRenderTime.Value;
        lastRenderTime = now;
        nextFrameTime = now + FrameInterval;
        if (delta > MaxFrameDelta)
            delta = MaxFrameDelta;

        Advance((float)delta.TotalSeconds);
        InvalidateVisual();
    }

    private void InitializeColumns()
    {
        var columnCount = Math.Max(1, (int)Math.Ceiling(fieldWidth / CellWidth));
        var rowCount = Math.Max(1, (int)Math.Ceiling(fieldHeight / CellHeight));
        columns.Clear();
        for (var index = 0; index < columnCount; index++)
        {
            var column = new RainColumn();
            column.Reset(random, rowCount, initial: true);
            columns.Add(column);
        }
    }

    private void Advance(float deltaSeconds)
    {
        if (columns.Count == 0 || fieldHeight <= 0d)
            return;

        var rowCount = (int)Math.Ceiling(fieldHeight / CellHeight);
        foreach (var column in columns)
        {
            column.Accumulator += deltaSeconds * column.Speed;
            while (column.Accumulator >= 1d)
            {
                column.Accumulator -= 1d;
                column.HeadRow++;
                column.AdvanceGlyphs(random);
                if (column.HeadRow - column.TrailLength > rowCount)
                    column.Reset(random, rowCount, initial: false);
            }
        }
    }

    private static int GetTrailBrushIndex(int depth, int trailLength)
    {
        var ratio = depth / (double)trailLength;
        return Math.Clamp((int)(ratio * TrailBrushCount), 0, TrailBrushCount - 1);
    }

    private static char NextGlyph(Random random) => GlyphAlphabet[random.Next(GlyphAlphabet.Length)];

    private static Brush[] CreateTrailBrushes()
    {
        var brushes = new Brush[TrailBrushCount];
        for (var index = 0; index < TrailBrushCount; index++)
        {
            var strength = 1d - (index / (double)TrailBrushCount);
            var alpha = (byte)Math.Clamp(Math.Pow(strength, 1.55d) * 255d, 0d, 255d);
            brushes[index] = CreateFrozenBrush(Color.FromArgb(alpha, 0, 255, 94));
        }

        return brushes;
    }

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private sealed class RainColumn
    {
        public int HeadRow;
        public double Speed;
        public double Accumulator;
        public char[] Glyphs = [];

        public int TrailLength => Glyphs.Length;

        public void Reset(Random random, int rowCount, bool initial)
        {
            var trailLength = 8 + random.Next(17);
            Glyphs = new char[trailLength];
            for (var index = 0; index < Glyphs.Length; index++)
                Glyphs[index] = NextGlyph(random);

            Speed = 7d + (random.NextDouble() * 11d);
            Accumulator = random.NextDouble();
            HeadRow = initial
                ? random.Next(-trailLength, Math.Max(1, rowCount + 1))
                : -random.Next(2, 14);
        }

        public void AdvanceGlyphs(Random random)
        {
            for (var index = Glyphs.Length - 1; index > 0; index--)
                Glyphs[index] = Glyphs[index - 1];

            Glyphs[0] = NextGlyph(random);

            if (Glyphs.Length > 3 && random.NextDouble() < 0.6d)
            {
                var index = random.Next(2, Glyphs.Length);
                Glyphs[index] = NextGlyph(random);
            }
        }
    }
}
