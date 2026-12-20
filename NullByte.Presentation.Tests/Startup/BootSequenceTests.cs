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
    public void Advance_WhenLinesAreDue_RevealsEachLineOnceInOrder()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));

        Assert.Equal(["first"], sequence.Advance(TimeSpan.Zero).Select(line => line.Text));
        Assert.Empty(sequence.Advance(TimeSpan.FromMilliseconds(500)));
        Assert.Equal(["second", "third"], sequence.Advance(TimeSpan.FromSeconds(2.1)).Select(line => line.Text));
        Assert.Empty(sequence.Advance(TimeSpan.FromSeconds(2.5)));
        Assert.False(sequence.IsComplete);
    }

    [Fact]
    public void Advance_AtDuration_CompletesWithFullProgress()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));

        var revealed = sequence.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(3, revealed.Count);
        Assert.True(sequence.IsComplete);
        Assert.Equal(1d, sequence.Progress);
    }

    [Fact]
    public void Advance_BeyondDuration_ClampsProgressAndStopsRevealing()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));

        var revealed = sequence.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(3, revealed.Count);
        Assert.True(sequence.IsComplete);
        Assert.Equal(1d, sequence.Progress);
        Assert.Empty(sequence.Advance(TimeSpan.FromSeconds(60)));
    }

    [Fact]
    public void Advance_NegativeElapsed_TreatsAsStart()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));

        var revealed = sequence.Advance(TimeSpan.FromSeconds(-1));

        Assert.Single(revealed);
        Assert.Equal("first", revealed[0].Text);
        Assert.Equal(0d, sequence.Progress);
    }

    [Fact]
    public void Advance_AtHalfDuration_ReportsHalfProgress()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));

        sequence.Advance(TimeSpan.FromSeconds(1.5));

        Assert.Equal(0.5d, sequence.Progress, precision: 3);
    }

    [Fact]
    public void Skip_WhileRunning_CompletesImmediatelyAndStopsRevealing()
    {
        var sequence = new BootSequence(TestLines, TimeSpan.FromSeconds(3));
        Assert.Single(sequence.Advance(TimeSpan.FromSeconds(0.5)));

        sequence.Skip();

        Assert.True(sequence.IsComplete);
        Assert.Equal(1d, sequence.Progress);
        Assert.Empty(sequence.Advance(TimeSpan.FromSeconds(1.5)));
        Assert.Empty(sequence.Advance(TimeSpan.FromSeconds(10)));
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
