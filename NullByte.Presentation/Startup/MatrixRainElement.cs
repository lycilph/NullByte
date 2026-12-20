using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace NullByte.Presentation.Startup;

public sealed class MatrixRainElement : FrameworkElement
{
    public const string GlyphAlphabet =
        "ｱｲｳｴｵｶｷｸｹｺｻｼｽｾｿﾀﾁﾂﾃﾄﾅﾆﾇﾈﾉ" +
        "αβγδεζηθλμπΩΨΣΔ" +
        "∑∆∇∞≈≠±⌘⌬" +
        "0123456789";

    private const double DefaultDensity = 1d;
    private const double CellWidth = 16d;
    private const double CellHeight = 19d;
    private const double GlyphFontSize = 15d;
    private const int TrailBrushCount = 16;
    private static readonly Color DefaultRainColor = Color.FromRgb(0, 255, 94);
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(33);
    private static readonly TimeSpan MaxFrameDelta = TimeSpan.FromMilliseconds(100);
    private static readonly Typeface GlyphTypeface = new(
        new FontFamily("Consolas"),
        FontStyles.Normal,
        FontWeights.Bold,
        FontStretches.Normal);

    public static readonly DependencyProperty RainColorProperty = DependencyProperty.Register(
        nameof(RainColor),
        typeof(Color),
        typeof(MatrixRainElement),
        new FrameworkPropertyMetadata(
            DefaultRainColor,
            FrameworkPropertyMetadataOptions.AffectsRender,
            OnRainColorChanged));

    public static readonly DependencyProperty DensityProperty = DependencyProperty.Register(
        nameof(Density),
        typeof(double),
        typeof(MatrixRainElement),
        new FrameworkPropertyMetadata(
            DefaultDensity,
            FrameworkPropertyMetadataOptions.AffectsRender,
            OnDensityChanged,
            CoerceDensity));

    private readonly Random random = new();
    private readonly List<RainColumn> columns = [];
    private SolidColorBrush headBrush = CreateFrozenBrush(Colors.White);
    private SolidColorBrush[] trailBrushes = [];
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
        RebuildBrushes();
    }

    public Color RainColor
    {
        get => (Color)GetValue(RainColorProperty);
        set => SetValue(RainColorProperty, value);
    }

    public double Density
    {
        get => (double)GetValue(DensityProperty);
        set => SetValue(DensityProperty, value);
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
            if (column.TrailLength == 0)
                continue;

            for (var depth = 0; depth < column.TrailLength; depth++)
            {
                var y = (column.HeadRow - depth) * CellHeight;
                if (y >= fieldHeight)
                    continue;
                if (y + CellHeight < 0d)
                    break;

                var brush = depth == 0
                    ? headBrush
                    : trailBrushes[GetTrailBrushIndex(depth, column.TrailLength)];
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

    private static void OnRainColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((MatrixRainElement)d).RebuildBrushes();
    }

    private static void OnDensityChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var element = (MatrixRainElement)d;
        if (element.fieldWidth > 0d && element.fieldHeight > 0d)
            element.InitializeColumns();
        element.InvalidateVisual();
    }

    private static object CoerceDensity(DependencyObject d, object baseValue)
    {
        var value = (double)baseValue;
        return double.IsNaN(value) ? DefaultDensity : Math.Clamp(value, 0d, 1d);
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
        var density = Density;
        columns.Clear();
        for (var index = 0; index < columnCount; index++)
        {
            var column = new RainColumn();
            if (random.NextDouble() < density)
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
            if (column.TrailLength == 0)
                continue;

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

    private void RebuildBrushes()
    {
        var color = RainColor;
        headBrush = CreateHeadBrush(color);
        trailBrushes = CreateTrailBrushes(color);
        InvalidateVisual();
    }

    private static int GetTrailBrushIndex(int depth, int trailLength)
    {
        var ratio = depth / (double)trailLength;
        return Math.Clamp((int)(ratio * TrailBrushCount), 0, TrailBrushCount - 1);
    }

    private static char NextGlyph(Random random) => GlyphAlphabet[random.Next(GlyphAlphabet.Length)];

    private static SolidColorBrush CreateHeadBrush(Color color)
    {
        var red = BlendTowardWhite(color.R, 0.84d);
        var green = BlendTowardWhite(color.G, 0.84d);
        var blue = BlendTowardWhite(color.B, 0.84d);
        return CreateFrozenBrush(Color.FromArgb(color.A, red, green, blue));
    }

    private static byte BlendTowardWhite(byte channel, double amount) =>
        (byte)Math.Round(channel + ((255 - channel) * amount));

    private static SolidColorBrush[] CreateTrailBrushes(Color color)
    {
        var brushes = new SolidColorBrush[TrailBrushCount];
        var opacity = color.A / 255d;
        for (var index = 0; index < TrailBrushCount; index++)
        {
            var strength = 1d - (index / (double)TrailBrushCount);
            var alpha = (byte)Math.Clamp(Math.Pow(strength, 1.55d) * 255d * opacity, 0d, 255d);
            brushes[index] = CreateFrozenBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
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
