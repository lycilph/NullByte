using NullByte.Presentation.Startup;

namespace NullByte.Presentation.Tests.Startup;

public sealed class BootSequenceTests
{
    private static readonly BootLine[] TestLines =
    [
        new(TimeSpan.Zero, "first", BootLineKind.Detail),
        new(TimeSpan.FromSeconds(1), "second", BootLineKind.Status),
        new(TimeSpan.FromSeconds(2), "third", BootLineKind.Ready)
    ];

    [Fact]
    public void AdvanceBy_WhenLineIsDue_RevealsEachLineOnceInOrder()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));

        Assert.Equal(["first"], sequence.AdvanceBy(TimeSpan.Zero).Select(line => line.Text));
        Assert.Empty(sequence.AdvanceBy(TimeSpan.FromMilliseconds(500)));
        Assert.Equal(["second"], sequence.AdvanceBy(TimeSpan.FromMilliseconds(500)).Select(line => line.Text));
        Assert.Empty(sequence.AdvanceBy(TimeSpan.FromMilliseconds(500)));
        Assert.Equal(["third"], sequence.AdvanceBy(TimeSpan.FromMilliseconds(500)).Select(line => line.Text));
        Assert.False(sequence.IsComplete);
    }

    [Fact]
    public void AdvanceBy_LargeDelta_RevealsAtMostOneLineAndWaitsFullGapAfterIt()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));

        Assert.Equal(["first"], sequence.AdvanceBy(TimeSpan.FromSeconds(30)).Select(line => line.Text));
        Assert.Empty(sequence.AdvanceBy(TimeSpan.FromMilliseconds(999)));
        Assert.Equal(["second"], sequence.AdvanceBy(TimeSpan.FromMilliseconds(1)).Select(line => line.Text));
        Assert.Empty(sequence.AdvanceBy(TimeSpan.FromMilliseconds(999)));
        Assert.Equal(["third"], sequence.AdvanceBy(TimeSpan.FromMilliseconds(1)).Select(line => line.Text));
    }

    [Fact]
    public void AdvanceBy_AfterLastLine_WaitsRemainingDurationThenCompletes()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));
        sequence.AdvanceBy(TimeSpan.FromSeconds(10));
        sequence.AdvanceBy(TimeSpan.FromSeconds(10));
        sequence.AdvanceBy(TimeSpan.FromSeconds(10));

        Assert.False(sequence.IsComplete);
        Assert.Empty(sequence.AdvanceBy(TimeSpan.FromMilliseconds(999)));
        Assert.False(sequence.IsComplete);
        Assert.Empty(sequence.AdvanceBy(TimeSpan.FromMilliseconds(1)));
        Assert.True(sequence.IsComplete);
        Assert.Equal(1d, sequence.Progress);
        Assert.Empty(sequence.AdvanceBy(TimeSpan.FromSeconds(60)));
    }

    [Fact]
    public void AdvanceBy_NegativeDelta_TreatsAsStartWithoutSkipping()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));

        var revealed = sequence.AdvanceBy(TimeSpan.FromSeconds(-1));

        Assert.Single(revealed);
        Assert.Equal("first", revealed[0].Text);
        Assert.Equal(0d, sequence.Progress);
        Assert.Empty(sequence.AdvanceBy(TimeSpan.FromSeconds(-1)));
    }

    [Fact]
    public void AdvanceBy_WithinLineGap_ReportsPartialProgress()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));
        sequence.AdvanceBy(TimeSpan.Zero);

        sequence.AdvanceBy(TimeSpan.FromMilliseconds(500));

        Assert.Equal(0.5d / 3d, sequence.Progress, precision: 3);
    }

    [Fact]
    public void Skip_WhileRunning_CompletesImmediatelyAndStopsRevealing()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));
        Assert.Single(sequence.AdvanceBy(TimeSpan.FromMilliseconds(500)));

        sequence.Skip();

        Assert.True(sequence.IsComplete);
        Assert.Equal(1d, sequence.Progress);
        Assert.Empty(sequence.AdvanceBy(TimeSpan.FromMilliseconds(500)));
        Assert.Empty(sequence.AdvanceBy(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void CreateDefault_ProvidesInWorldBootSequenceWithinTargetDuration()
    {
        var sequence = BootSequence.CreateDefault();

        Assert.InRange(sequence.Duration, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(5));
        Assert.NotEmpty(sequence.Lines);
        Assert.All(sequence.Lines, line => Assert.InRange(line.AppearsAt, TimeSpan.Zero, sequence.Duration));
        Assert.Equal(sequence.Lines.OrderBy(line => line.AppearsAt), sequence.Lines);
        Assert.Contains(sequence.Lines, line => line.Text.Contains("NB-0001", StringComparison.Ordinal));
        Assert.Contains(sequence.Lines, line => line.Text.Contains("SYSTEM", StringComparison.Ordinal));
        Assert.Contains(sequence.Lines, line => line.Text.Contains("READY", StringComparison.Ordinal));
    }
}
