using NullByte.ConsoleUI.Tests.Infrastructure;

namespace NullByte.ConsoleUI.Tests.Commands;

public sealed class DialogueCommandsTests
{
    [Fact]
    public async Task System_OpensTheFullscreenChannelAndEscapeClosesIt()
    {
        var harness = ConsoleTestSetup.CreateHarness();
        var sawDialogue = false;
        harness.Terminal.FullScreenShown = view =>
        {
            Assert.Equal("SYSTEM CHANNEL", view.Title);
            Assert.True(harness.Session.Dialogue.IsOpen);
            sawDialogue = true;
        };
        harness.Terminal.QueueFullScreenKeys(ConsoleKey.Escape);

        await harness.RunAsync("system");

        Assert.True(sawDialogue);
        Assert.Null(harness.Terminal.Screen);
        Assert.False(harness.Session.Dialogue.IsOpen);
    }

    [Theory]
    [InlineData("system 1")]
    [InlineData("system close")]
    [InlineData("system 0")]
    public async Task LegacyArguments_AreRejected(string command)
    {
        var harness = ConsoleTestSetup.CreateHarness();
        await harness.RunAsync(command);
        Assert.Contains("Usage: system", harness.Output);
        Assert.False(harness.Session.Dialogue.IsOpen);
    }
}
