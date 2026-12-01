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
    public async Task Opening_system_shows_the_fullscreen_dialogue_menu()
    {
        var harness = CreateHarness();
        harness.Terminal.WriteLine("previous terminal output");

        await harness.RunAsync("system");

        Assert.Contains("previous terminal output", harness.Terminal.Lines);
        Assert.NotNull(harness.Terminal.Screen);
        Assert.Contains(harness.Terminal.Screen!.Lines, line => line.Contains("SYSTEM CHANNEL"));
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("What are you?"));
        Assert.True(harness.Session.Dialogue.IsOpen);
        Assert.Contains("previous terminal output", harness.Terminal.Lines);
    }

    [Fact]
    public async Task Number_key_immediately_selects_an_option_and_updates_the_screen()
    {
        var harness = CreateHarness();
        await harness.RunAsync("system");

        Assert.True(harness.Terminal.Press('1', ConsoleKey.D1));

        Assert.Contains(harness.Terminal.Screen!.Lines, line =>
            line.Contains("I am the supervisory process for this runtime."));
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("What are you?"));
        Assert.Contains("topic.what-are-you", harness.State.Narrative.CompletedDialogues);
    }

    [Fact]
    public async Task Arrow_keys_move_the_inverse_highlight_and_enter_activates_it()
    {
        var harness = CreateHarness();
        await harness.RunAsync("system");
        var first = harness.Terminal.Screen!;
        Assert.Single(first.InvertedRows!);

        harness.Terminal.Press(ConsoleKey.DownArrow);
        var second = harness.Terminal.Screen!;

        Assert.NotEqual(first.InvertedRows, second.InvertedRows);
        harness.Terminal.Press(ConsoleKey.Enter);

        Assert.Contains(harness.Terminal.Screen!.Lines, line => line.Contains("No task is currently assigned")
            || line.Contains("You are"));
    }

    [Fact]
    public async Task Selection_wraps_from_first_to_last_and_back()
    {
        var harness = CreateHarness();
        await harness.RunAsync("system");

        harness.Terminal.Press(ConsoleKey.UpArrow);
        var last = harness.Terminal.Screen!.InvertedRows!.Single();
        harness.Terminal.Press(ConsoleKey.DownArrow);

        Assert.NotEqual(last, harness.Terminal.Screen!.InvertedRows!.Single());
    }

    [Fact]
    public async Task Escape_closes_the_channel_and_an_unfinished_scene_restarts_from_the_top()
    {
        var harness = CreateHarness();
        harness.Terminal.WriteLine("previous terminal output");
        harness.State.Narrative.CompleteMilestone(FirstScript);
        await harness.RunAsync("system");
        harness.Terminal.Press('1', ConsoleKey.D1);
        Assert.Contains(harness.Terminal.Screen!.Lines, line => line.Contains("Did NB-0001 author"));

        harness.Terminal.Press(ConsoleKey.Escape);

        Assert.Contains("previous terminal output", harness.Terminal.Lines);
        Assert.Null(harness.Terminal.Screen);
        Assert.False(harness.Session.Dialogue.IsOpen);
        Assert.Empty(harness.State.Narrative.CompletedDialogues);
        Assert.Single(harness.Session.Dialogue.GetPendingScenes());

        await harness.RunAsync("system");
        Assert.Contains(harness.Terminal.Screen!.Lines, line => line.Contains("Process baseline"));
        harness.Terminal.Press('1', ConsoleKey.D1);
        Assert.Contains(harness.Terminal.Screen!.Lines, line => line.Contains("Did NB-0001 author"));
    }

    [Fact]
    public async Task System_takes_no_arguments_any_more()
    {
        var harness = CreateHarness();
        var output = await harness.RunAndCaptureAsync("system close");
        Assert.Contains(output, line => line.Contains("Usage: system"));
        Assert.False(harness.Session.Dialogue.IsOpen);
    }
}
