using NullByte.ConsoleUI.Tests.Infrastructure;
using NullByte.ConsoleUI.Terminal;
using NullByte.Core.Domain;

namespace NullByte.ConsoleUI.Tests;

public sealed class DialogueCommandTests
{
    private const string FirstScript = "tutorial.expansion.first-script";

    private static ConsoleTestHarness CreateHarness(NarrativeProgressionMode mode = NarrativeProgressionMode.Freeplay)
        => ConsoleTestSetup.CreateHarness(new ConsoleTestOptions { ProgressionMode = mode });

    [Fact]
    public void The_system_command_is_hidden_in_a_tutorial_until_the_first_script()
    {
        var harness = CreateHarness(NarrativeProgressionMode.Tutorial);

        Assert.False(harness.Registry.TryGet("system", out _));

        harness.Session.Narrative.ScriptStarted();

        Assert.True(harness.Registry.TryGet("system", out var command));
        Assert.False(command!.Debug);
    }

    [Fact]
    public async Task Opening_the_channel_shows_topics_and_escape_closes_it()
    {
        var harness = CreateHarness();
        FullScreenView? shown = null;
        harness.Terminal.FullScreenShown = view => shown = view;
        harness.Terminal.QueueFullScreenKeys(ConsoleKey.Escape);

        await harness.RunAsync("system");

        Assert.NotNull(shown);
        Assert.Equal("SYSTEM CHANNEL", shown.Title);
        Assert.Contains(shown.Lines, line => line.Contains("What are you?"));
        Assert.Contains(shown.Lines, line => line.Contains("What am I?"));
        Assert.Null(harness.Terminal.Screen);
        Assert.False(harness.Session.Dialogue.IsOpen);
    }

    [Fact]
    public async Task Selecting_a_topic_replaces_the_menu_with_the_answer_and_updated_choices()
    {
        var harness = CreateHarness();
        var views = new List<FullScreenView>();
        harness.Terminal.FullScreenShown = views.Add;
        harness.Terminal.QueueFullScreenKeys(ConsoleKey.D1, ConsoleKey.Enter, ConsoleKey.Escape);

        await harness.RunAsync("system");

        var answerView = Assert.Single(views.Skip(1));
        Assert.StartsWith("I am the supervisory process for this runtime.", answerView.Lines[0]);
        Assert.Contains(answerView.Lines, line => line.Contains("I am the supervisory process for this runtime."));
        // The topic remains available in the refreshed menu; it is a current choice, not stale screen content.
        Assert.Single(answerView.Lines, line => line.Contains("What are you?"));
        Assert.Contains("topic.what-are-you", harness.State.Narrative.CompletedDialogues);
        Assert.False(harness.Session.Dialogue.IsOpen);
    }

    [Fact]
    public async Task A_scene_can_be_answered_through_fullscreen_selections()
    {
        var harness = CreateHarness();
        harness.State.Narrative.CompleteMilestone(FirstScript);
        var views = new List<FullScreenView>();
        harness.Terminal.FullScreenShown = views.Add;
        harness.Terminal.QueueFullScreenKeys(
            ConsoleKey.D1, ConsoleKey.Enter,
            ConsoleKey.D3, ConsoleKey.Enter,
            ConsoleKey.D2, ConsoleKey.Enter,
            ConsoleKey.Escape);

        await harness.RunAsync("system");

        Assert.Contains(views.SelectMany(view => view.Lines),
            line => line.Contains("Did NB-0001 author this process?"));
        Assert.Contains(views.SelectMany(view => view.Lines),
            line => line.Contains("Correction. It may not matter."));
        Assert.Contains("scene.baseline", harness.State.Narrative.CompletedDialogues);
        Assert.True(harness.State.Narrative.HasChosen("scene.baseline.root", "why"));
        Assert.False(harness.Session.Dialogue.IsOpen);
    }

    [Fact]
    public async Task Escaping_mid_scene_leaves_the_scene_pending()
    {
        var harness = CreateHarness();
        harness.State.Narrative.CompleteMilestone(FirstScript);
        harness.Terminal.QueueFullScreenKeys(
            ConsoleKey.D1, ConsoleKey.Enter,
            ConsoleKey.Escape);

        await harness.RunAsync("system");

        Assert.False(harness.Session.Dialogue.IsOpen);
        Assert.Empty(harness.State.Narrative.CompletedDialogues);
        Assert.Single(harness.Session.Dialogue.GetPendingScenes());
    }

    [Theory]
    [InlineData("system 1")]
    [InlineData("system close")]
    [InlineData("system 0")]
    [InlineData("system banana")]
    [InlineData("system 1 2")]
    public async Task Legacy_arguments_are_rejected_without_opening_the_channel(string commandLine)
    {
        var harness = CreateHarness();

        var output = await harness.RunAndCaptureAsync(commandLine);

        Assert.Contains("Usage: system", output);
        Assert.False(harness.Session.Dialogue.IsOpen);
    }
}
