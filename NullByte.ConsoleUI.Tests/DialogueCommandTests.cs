using NullByte.ConsoleUI.Tests.Infrastructure;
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
    public async Task Opening_the_channel_shows_the_topics_and_how_to_pick_one()
    {
        var harness = CreateHarness();

        var output = await harness.RunAndCaptureAsync("system");

        Assert.Contains("SYSTEM CHANNEL", output);
        Assert.Contains("  1. What are you?  (new)", output);
        Assert.Contains("  2. What am I?  (new)", output);
        Assert.Contains("Pick an option with: system <number>. Leave with: system close", output);
        Assert.True(harness.Session.Dialogue.IsOpen);
    }

    [Fact]
    public async Task Picking_a_topic_prints_the_answer_and_marks_it_as_asked()
    {
        var harness = CreateHarness();
        await harness.RunAsync("system");

        var output = await harness.RunAndCaptureAsync("system 1");

        Assert.Contains(output, line => line.Contains("I am the supervisory process for this runtime."));
        Assert.Contains("  1. What are you?", output);
        Assert.DoesNotContain("  1. What are you?  (new)", output);
        Assert.Contains("topic.what-are-you", harness.State.Narrative.CompletedDialogues);
    }

    [Fact]
    public async Task A_scene_is_answered_with_numbers_and_the_replies_are_echoed()
    {
        var harness = CreateHarness();
        harness.State.Narrative.CompleteMilestone(FirstScript);
        await harness.RunAsync("system");

        var question = await harness.RunAndCaptureAsync("system 1");
        Assert.Contains(question, line => line.Contains("Did NB-0001 author this process?"));
        Assert.Contains("  3. Why does that matter?", question);
        Assert.Contains("Reply with: system <number>. Leave with: system close (the query stays pending)", question);

        var answer = await harness.RunAndCaptureAsync("system 3");
        Assert.Contains("> Why does that matter?", answer);
        Assert.Contains(answer, line => line.Contains("Correction. It may not matter."));

        await harness.RunAsync("system 2");

        Assert.Contains("scene.baseline", harness.State.Narrative.CompletedDialogues);
        Assert.True(harness.State.Narrative.HasChosen("scene.baseline.root", "why"));
    }

    [Fact]
    public async Task Closing_the_channel_part_way_leaves_the_scene_pending()
    {
        var harness = CreateHarness();
        harness.State.Narrative.CompleteMilestone(FirstScript);
        await harness.RunAsync("system");
        await harness.RunAsync("system 1");

        var output = await harness.RunAndCaptureAsync("system close");

        Assert.Contains("SYSTEM channel closed.", output);
        Assert.False(harness.Session.Dialogue.IsOpen);
        Assert.Empty(harness.State.Narrative.CompletedDialogues);
        Assert.Single(harness.Session.Dialogue.GetPendingScenes());
    }

    [Fact]
    public async Task Zero_closes_the_channel_too()
    {
        var harness = CreateHarness();
        await harness.RunAsync("system");

        await harness.RunAsync("system 0");

        Assert.False(harness.Session.Dialogue.IsOpen);
    }

    [Fact]
    public async Task Picking_before_opening_the_channel_says_so()
    {
        var harness = CreateHarness();

        var output = await harness.RunAndCaptureAsync("system 1");

        Assert.Contains("The channel is not open. Use 'system' to open it.", output);
        Assert.Empty(harness.State.Narrative.CompletedDialogues);
    }

    [Fact]
    public async Task Closing_a_channel_that_is_not_open_says_so()
    {
        var harness = CreateHarness();

        var output = await harness.RunAndCaptureAsync("system close");

        Assert.Contains("The channel is not open.", output);
    }

    [Fact]
    public async Task A_number_that_is_not_an_option_is_rejected()
    {
        var harness = CreateHarness();
        await harness.RunAsync("system");

        var output = await harness.RunAndCaptureAsync("system 99");

        Assert.Contains("There is no option 99. Use 'system' to see the options again.", output);
    }

    [Theory]
    [InlineData("system banana")]
    [InlineData("system -1")]
    public async Task Anything_else_prints_the_usage(string commandLine)
    {
        var harness = CreateHarness();
        await harness.RunAsync("system");

        var output = await harness.RunAndCaptureAsync(commandLine);

        Assert.Contains("Usage: system [<number>|close]", output);
    }

    [Fact]
    public async Task Too_many_arguments_print_the_usage()
    {
        var harness = CreateHarness();

        var output = await harness.RunAndCaptureAsync("system 1 2");

        Assert.Contains("Usage: system [<number>|close]", output);
    }
}
