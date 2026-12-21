using System.Diagnostics;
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
    private const int DefaultStreamsPerColumn = 5;
    private const double CellWidth = 16d;
    private const double CellHeight = 19d;
    private const double GlyphFontSize = 15d;
    private const int TrailBrushCount = 16;
    private static readonly Color DefaultRainColor = Color.FromRgb(0, 255, 94);
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(33);
    private static readonly TimeSpan MaxFrameDelta = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan SlowRenderThreshold = TimeSpan.FromMilliseconds(16);
    private static readonly TimeSpan SlowFrameGapThreshold = TimeSpan.FromMilliseconds(66);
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

    public static readonly DependencyProperty StreamsPerColumnProperty = DependencyProperty.Register(
        nameof(StreamsPerColumn),
        typeof(int),
        typeof(MatrixRainElement),
        new FrameworkPropertyMetadata(
            DefaultStreamsPerColumn,
            FrameworkPropertyMetadataOptions.AffectsRender,
            OnStreamsPerColumnChanged,
            CoerceStreamsPerColumn));

    private readonly Random random = new();
    private readonly List<RainColumn> columns = [];
    private readonly Dictionary<(char Glyph, int BrushIndex), FormattedText> glyphCache = [];
    private SolidColorBrush headBrush = CreateFrozenBrush(Colors.White);
    private SolidColorBrush[] trailBrushes = [];
    private TimeSpan? lastRenderTime;
    private TimeSpan nextFrameTime;
    private double fieldWidth;
    private double fieldHeight;
    private double cachedPixelsPerDip;
    private bool isRunning;
    private bool isWarm;
    private int brushVersion;
    private int cacheMisses;
    private Task? warmUpTask;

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

    public int StreamsPerColumn
    {
        get => (int)GetValue(StreamsPerColumnProperty);
        set => SetValue(StreamsPerColumnProperty, value);
    }

    /// <summary>True once the glyph cache has been fully pre-built for the current color and DPI.</summary>
    public bool IsWarm => isWarm;

    /// <summary>
    /// Pre-builds and pre-formats every glyph/brush combination on a thread-pool thread, then merges the
    /// result into the render cache on the calling (UI) thread. Never throws: on failure the lazy cache is used.
    /// Call before <see cref="Start"/> so the first animated frames do not pay for font fallback and text formatting.
    /// </summary>
    public Task WarmUpAsync()
    {
        if (isWarm)
            return Task.CompletedTask;
        if (warmUpTask is { IsCompleted: false })
            return warmUpTask;

        return warmUpTask = WarmUpCoreAsync();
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
        var started = Stopwatch.GetTimestamp();
        RenderRain(drawingContext);
        var elapsed = Stopwatch.GetElapsedTime(started);
        if (elapsed > SlowRenderThreshold)
        {
            Trace.WriteLine(
                $"[Rain] slow OnRender {elapsed.TotalMilliseconds:0.0} ms (cache {glyphCache.Count} entries, {cacheMisses} misses since last report, warm={isWarm})");
            cacheMisses = 0;
        }
    }

    private void RenderRain(DrawingContext drawingContext)
    {
        drawingContext.DrawRectangle(
            Brushes.Black,
            null,
            new Rect(0d, 0d, Math.Max(0d, fieldWidth), Math.Max(0d, fieldHeight)));

        if (columns.Count == 0 || fieldHeight <= 0d)
            return;

        var rowCount = Math.Max(1, (int)Math.Ceiling(fieldHeight / CellHeight));
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (Math.Abs(pixelsPerDip - cachedPixelsPerDip) > 0.0001d)
        {
            cachedPixelsPerDip = pixelsPerDip;
            glyphCache.Clear();
            isWarm = false;
        }

        for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
        {
            var x = columnIndex * CellWidth;
            if (x >= fieldWidth)
                break;

            var column = columns[columnIndex];
            if (column.Streams.Length == 0)
                continue;

            Array.Fill(column.CellBrushIndices, -1);
            foreach (var stream in column.Streams)
            {
                for (var depth = 0; depth < stream.TrailLength; depth++)
                {
                    var row = stream.HeadRow - depth;
                    if (row < 0)
                        break;
                    if (row >= rowCount)
                        continue;

                    column.CellGlyphs[row] = stream.Glyphs[depth];
                    column.CellBrushIndices[row] = depth == 0
                        ? 0
                        : GetTrailBrushIndex(depth, stream.TrailLength) + 1;
                }
            }

            for (var row = 0; row < rowCount; row++)
            {
                var brushIndex = column.CellBrushIndices[row];
                if (brushIndex < 0)
                    continue;

                var text = GetGlyphText(column.CellGlyphs[row], brushIndex, pixelsPerDip);
                var y = row * CellHeight;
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
        ((MatrixRainElement)d).ReinitializeColumns();
    }

    private static void OnStreamsPerColumnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((MatrixRainElement)d).ReinitializeColumns();
    }

    private static object CoerceDensity(DependencyObject d, object baseValue)
    {
        var value = (double)baseValue;
        return double.IsNaN(value) ? DefaultDensity : Math.Clamp(value, 0d, 1d);
    }

    private static object CoerceStreamsPerColumn(DependencyObject d, object baseValue) =>
        Math.Max(1, (int)baseValue);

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
        if (delta > SlowFrameGapThreshold)
            Trace.WriteLine($"[Rain] frame gap {delta.TotalMilliseconds:0} ms");
        if (delta > MaxFrameDelta)
            delta = MaxFrameDelta;

        Advance((float)delta.TotalSeconds);
        InvalidateVisual();
    }

    private void ReinitializeColumns()
    {
        if (fieldWidth > 0d && fieldHeight > 0d)
            InitializeColumns();
        InvalidateVisual();
    }

    private void InitializeColumns()
    {
        var columnCount = Math.Max(1, (int)Math.Ceiling(fieldWidth / CellWidth));
        var rowCount = Math.Max(1, (int)Math.Ceiling(fieldHeight / CellHeight));
        var density = Density;
        var streamsPerColumn = StreamsPerColumn;
        columns.Clear();
        for (var index = 0; index < columnCount; index++)
        {
            var column = new RainColumn();
            if (random.NextDouble() < density)
            {
                column.Streams = new RainStream[streamsPerColumn];
                for (var streamIndex = 0; streamIndex < streamsPerColumn; streamIndex++)
                {
                    var stream = new RainStream();
                    stream.Reset(random, rowCount, initial: true);
                    column.Streams[streamIndex] = stream;
                }

                column.CellGlyphs = new char[rowCount];
                column.CellBrushIndices = new int[rowCount];
            }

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
            foreach (var stream in column.Streams)
            {
                stream.Accumulator += deltaSeconds * stream.Speed;
                while (stream.Accumulator >= 1d)
                {
                    stream.Accumulator -= 1d;
                    stream.HeadRow++;
                    stream.AdvanceGlyphs(random);
                    if (stream.HeadRow - stream.TrailLength > rowCount)
                        stream.Reset(random, rowCount, initial: false);
                }
            }
        }
    }

    private void RebuildBrushes()
    {
        var color = RainColor;
        headBrush = CreateHeadBrush(color);
        trailBrushes = CreateTrailBrushes(color);
        glyphCache.Clear();
        brushVersion++;
        isWarm = false;
        InvalidateVisual();
    }

    private FormattedText GetGlyphText(char glyph, int brushIndex, double pixelsPerDip)
    {
        var key = (glyph, brushIndex);
        if (glyphCache.TryGetValue(key, out var text))
            return text;

        cacheMisses++;
        var brush = brushIndex == 0
            ? headBrush
            : trailBrushes[brushIndex - 1];
        text = CreateGlyphText(glyph, brush, pixelsPerDip);
        glyphCache[key] = text;
        return text;
    }

    private async Task WarmUpCoreAsync()
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var head = headBrush;
            var trails = trailBrushes;
            var version = brushVersion;

            var table = await Task.Run(() => BuildGlyphTable(head, trails, pixelsPerDip));

            // Back on the UI thread. Discard the result if the color changed while it was being built.
            if (version != brushVersion)
                return;

            if (Math.Abs(pixelsPerDip - cachedPixelsPerDip) > 0.0001d)
            {
                cachedPixelsPerDip = pixelsPerDip;
                glyphCache.Clear();
            }

            foreach (var (key, text) in table)
                glyphCache.TryAdd(key, text);

            isWarm = true;
            Trace.WriteLine(
                $"[Rain] glyph warm-up merged: {table.Count} entries, {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms since request");
        }
        catch (Exception exception)
        {
            Trace.WriteLine($"[Rain] glyph warm-up failed, falling back to lazy cache: {exception.Message}");
        }
    }

    private static Dictionary<(char Glyph, int BrushIndex), FormattedText> BuildGlyphTable(
        SolidColorBrush head,
        SolidColorBrush[] trails,
        double pixelsPerDip)
    {
        var started = Stopwatch.GetTimestamp();
        var table = new Dictionary<(char Glyph, int BrushIndex), FormattedText>(
            GlyphAlphabet.Length * (TrailBrushCount + 1));
        foreach (var glyph in GlyphAlphabet)
        {
            for (var brushIndex = 0; brushIndex <= TrailBrushCount; brushIndex++)
            {
                var brush = brushIndex == 0 ? head : trails[brushIndex - 1];
                table[(glyph, brushIndex)] = CreateGlyphText(glyph, brush, pixelsPerDip);
            }
        }

        Trace.WriteLine(
            $"[Rain] glyph table built off-thread: {table.Count} entries in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms");
        return table;
    }

    private static FormattedText CreateGlyphText(char glyph, Brush brush, double pixelsPerDip)
    {
        var text = new FormattedText(
            glyph.ToString(),
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            GlyphTypeface,
            GlyphFontSize,
            brush,
            pixelsPerDip);

        // FormattedText formats lazily; touching Width forces formatting (and font fallback) now
        // instead of on the first frame that draws this glyph.
        _ = text.Width;
        return text;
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
        public RainStream[] Streams = [];
        public char[] CellGlyphs = [];
        public int[] CellBrushIndices = [];
    }

    private sealed class RainStream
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
