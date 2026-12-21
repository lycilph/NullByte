using NullByte.Presentation.Terminal;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class TerminalHistoryTests
{
    [Fact]
    public void Record_WithWhitespaceAndConsecutiveDuplicates_StoresOnlyNonBlankDistinctConsecutiveEntries()
    {
        var history = new TerminalHistory();
        history.Record("status");
        history.Record("   ");
        history.Record("status");
        history.Record("scan");
        history.Record("status");

        Assert.Equal(["status", "scan", "status"], history.Entries);
    }

    [Fact]
    public void Previous_WithNoEntries_ReturnsNullAndStaysNotBrowsing()
    {
        var history = new TerminalHistory();

        Assert.Null(history.Previous("draft"));
        Assert.False(history.IsBrowsing);
    }

    [Fact]
    public void Previous_FromCurrentInput_SavesDraftAndCyclesToOldestWithoutWrapping()
    {
        var history = new TerminalHistory();
        history.Record("status");
        history.Record("scan");

        Assert.Equal("scan", history.Previous("draft"));
        Assert.Equal("status", history.Previous("ignored"));
        Assert.Equal("status", history.Previous("ignored"));
        Assert.True(history.IsBrowsing);
    }

    [Fact]
    public void Next_BeyondNewest_RestoresSavedDraftAndStopsBrowsing()
    {
        var history = new TerminalHistory();
        history.Record("status");
        history.Record("scan");
        Assert.Equal("scan", history.Previous("draft"));

        Assert.Equal("draft", history.Next());
        Assert.False(history.IsBrowsing);
        Assert.Null(history.Next());
    }

    [Fact]
    public void Previous_AfterReturningToDraft_CapturesEditedDraftAgain()
    {
        var history = new TerminalHistory();
        history.Record("status");

        Assert.Equal("status", history.Previous("first"));
        Assert.Equal("first", history.Next());
        Assert.Equal("status", history.Previous("second"));
        Assert.Equal("second", history.Next());
    }

    [Fact]
    public void Record_WhileBrowsing_EndsBrowsingAndClearsDraft()
    {
        var history = new TerminalHistory();
        history.Record("status");
        Assert.Equal("status", history.Previous("draft"));

        history.Record("scan");

        Assert.False(history.IsBrowsing);
        Assert.Equal("scan", history.Previous("next"));
        Assert.Equal("next", history.Next());
    }

    [Fact]
    public void ResetNavigation_WhileBrowsing_StopsBrowsingAndClearsDraft()
    {
        var history = new TerminalHistory();
        history.Record("status");
        Assert.Equal("status", history.Previous("draft"));

        history.ResetNavigation();

        Assert.False(history.IsBrowsing);
        Assert.Null(history.Next());
        Assert.Equal("status", history.Previous("fresh"));
        Assert.Equal("fresh", history.Next());
    }
}
