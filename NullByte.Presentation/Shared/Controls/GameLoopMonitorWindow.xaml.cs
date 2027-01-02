using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using NullByte.Core.Runtime;

namespace NullByte.Presentation.Shared.Controls;

/// <summary>Charts the last 30 seconds of loop timings, polling the monitor at 10 Hz.</summary>
public partial class GameLoopMonitorWindow : Window
{
    private static readonly TimeSpan History = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan AverageWindow = TimeSpan.FromSeconds(1);

    private readonly GameLoopMonitor monitor;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(100) };

    public GameLoopMonitorWindow(GameLoopMonitor monitor)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        this.monitor = monitor;
        InitializeComponent();
        StylePlot();

        // A disabled monitor leaves the last chart on screen for inspection.
        timer.Tick += (_, _) =>
        {
            if (monitor.IsEnabled)
                Redraw();
        };
        timer.Start();
        Closed += (_, _) => timer.Stop();
    }

    private void StylePlot()
    {
        var plot = Chart.Plot;
        plot.FigureBackground.Color = ScottPlot.Color.FromHex("#15181D");
        plot.DataBackground.Color = ScottPlot.Color.FromHex("#1D2127");
        plot.Axes.Color(ScottPlot.Color.FromHex("#C8C8C8"));
        plot.Grid.MajorLineColor = ScottPlot.Color.FromHex("#30353D");
        plot.Legend.BackgroundColor = ScottPlot.Color.FromHex("#1D2127");
        plot.Legend.FontColor = ScottPlot.Color.FromHex("#E6E6E6");
        plot.XLabel("seconds ago");
        plot.YLabel("ms of work");
        Chart.UserInputProcessor.Disable();
    }

    private void Redraw()
    {
        var now = monitor.Now;
        var all = monitor.Snapshot();

        // Average over everything retained so the oldest visible points have a full window.
        var averages = GameLoopStatistics.MovingAverage(all, AverageWindow);
        var first = Array.FindIndex(all, sample => now - sample.At <= History);
        var samples = first < 0 ? [] : all[first..];

        var plot = Chart.Plot;
        plot.Clear();
        if (samples.Length == 0)
        {
            Summary.Text = "No ticks in the last 30 s (paused?).";
            Chart.Refresh();
            return;
        }

        averages = averages[first..];
        var xs = samples.Select(sample => (sample.At - now).TotalSeconds).ToArray();
        var work = samples.Select(sample => sample.Work.TotalMilliseconds).ToArray();

        var ticks = plot.Add.ScatterLine(xs, work);
        ticks.LegendText = "Tick";
        ticks.Color = ScottPlot.Color.FromHex("#5B7C99");
        ticks.LineWidth = 1;

        var average = plot.Add.ScatterLine(xs, averages);
        average.LegendText = "1 s average";
        average.Color = ScottPlot.Color.FromHex("#FFD166");
        average.LineWidth = 2;

        var outliers = Enumerable.Range(0, samples.Length)
            .Where(index => GameLoopStatistics.IsOutlier(samples[index], averages[index]))
            .ToArray();
        if (outliers.Length > 0)
        {
            var markers = plot.Add.ScatterPoints(
                outliers.Select(index => xs[index]).ToArray(),
                outliers.Select(index => work[index]).ToArray());
            markers.LegendText = "Outlier";
            markers.Color = ScottPlot.Color.FromHex("#FF5C5C");
            markers.MarkerSize = 7;
        }

        // The budget line is usually far above the data, so it does not set the scale.
        var budget = plot.Add.HorizontalLine(samples[^1].Budget.TotalMilliseconds / samples[^1].Steps);
        budget.Color = ScottPlot.Color.FromHex("#FF5C5C");
        budget.LinePattern = ScottPlot.LinePattern.Dashed;

        plot.Axes.SetLimits(-History.TotalSeconds, 0, 0, Math.Max(work.Max() * 1.2, 1));
        plot.ShowLegend(ScottPlot.Alignment.UpperLeft);
        Chart.Refresh();

        var recent = samples.Where(sample => now - sample.At <= AverageWindow).ToArray();
        var load = recent.Length == 0
            ? 0
            : recent.Sum(sample => sample.Work.TotalMilliseconds) /
              recent.Sum(sample => sample.Budget.TotalMilliseconds);
        Summary.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Last 1 s: avg {(recent.Length == 0 ? 0 : recent.Average(sample => sample.Work.TotalMilliseconds)):0.00} ms, " +
            $"{recent.Sum(sample => sample.Steps)} ticks, {load:P1} of budget\n" +
            $"Last 30 s: max {work.Max():0.00} ms, {outliers.Length} outliers, " +
            $"{samples.Count(sample => sample.Work > sample.Budget)} over budget, " +
            $"{samples.Sum(sample => sample.Dropped.TotalMilliseconds):0} ms simulation time dropped\n" +
            $"Budget per tick: {samples[^1].Budget.TotalMilliseconds / samples[^1].Steps:0.##} ms");
    }
}
