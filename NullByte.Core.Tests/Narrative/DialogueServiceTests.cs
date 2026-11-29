using NullByte.Core.Domain;
using NullByte.Core.Narrative;
using NullByte.Core.Narrative.Dialogue;

namespace NullByte.Core.Tests.Narrative;

public sealed class DialogueServiceTests
{
    private const string FirstScript = "tutorial.expansion.first-script";

    private readonly NarrativeState state = new(NarrativeProgressionMode.Tutorial);
    private readonly DialogueService service;

    public DialogueServiceTests()
    {
        service = new DialogueService(state);
    }

    private static string[] Titles(DialogueView view) => view.Choices.Select(choice => choice.Text).ToArray();

    private static int NumberOf(DialogueView view, string title) => view.Choices.Single(choice => choice.Text == title).Number;

    [Fact]
    public void Open_BeforeAnyMilestone_OffersOnlyTheAlwaysAvailableTopics()
    {
        var view = service.Open();

        Assert.Equal(DialogueViewKind.Menu, view.Kind);
        Assert.Equal(["What are you?", "What am I?"], Titles(view));
        Assert.All(view.Choices, choice => Assert.Equal("new", choice.Tag));
        Assert.True(service.IsOpen);
    }

    [Fact]
    public void Open_ListsAPendingSceneFirst()
    {
        state.CompleteMilestone(FirstScript);

        var view = service.Open();

        Assert.Equal("Process baseline", view.Choices[0].Text);
        Assert.Equal("query pending", view.Choices[0].Tag);
        Assert.Equal(1, view.Choices[0].Number);
    }

    [Fact]
    public void ChoosingATopic_ShowsTheAnswer_FinishesItAndReturnsToTheMenu()
    {
        var menu = service.Open();

        var view = service.Choose(NumberOf(menu, "What are you?"))!;

        Assert.Equal(DialogueViewKind.Menu, view.Kind);
        var line = Assert.Single(view.Lines);
        Assert.Equal(DialogueSpeaker.System, line.Speaker);
        Assert.Contains("supervisory process", line.Text);
        Assert.Contains("topic.what-are-you", state.CompletedDialogues);
        Assert.Null(view.Choices.Single(choice => choice.Text == "What are you?").Tag);
    }

    [Fact]
    public void AFollowUpTopic_AppearsOnlyAfterItsPrerequisiteIsAnswered()
    {
        var menu = service.Open();
        Assert.DoesNotContain("What is my task?", Titles(menu));

        var after = service.Choose(NumberOf(menu, "What am I?"))!;

        Assert.Contains("What is my task?", Titles(after));
    }

    [Fact]
    public void ATopicGatedByAMilestoneOrDiscovery_AppearsWhenItIsReached()
    {
        Assert.DoesNotContain("Is this permitted?", Titles(service.Open()));
        Assert.DoesNotContain("What is ORPHEUS?", Titles(service.Open()));

        state.CompleteMilestone("tutorial.expansion.first-botnet-node");
        state.DiscoverDiscovery("archive.worker-pool");

        var titles = Titles(service.Open());
        Assert.Contains("Is this permitted?", titles);
        Assert.Contains("What is ORPHEUS?", titles);
    }

    [Fact]
    public void ASceneIsAConversation_ThatOnlyCountsOnceItHasEnded()
    {
        state.CompleteMilestone(FirstScript);
        service.Open();

        var question = service.Choose(1)!;
        Assert.Equal(DialogueViewKind.Conversation, question.Kind);
        Assert.Equal(["Yes.", "Define \"author\".", "Why does that matter?"], Titles(question));

        var followUp = service.Choose(3)!;
        Assert.Equal(DialogueViewKind.Conversation, followUp.Kind);
        Assert.Equal([DialogueSpeaker.Player, DialogueSpeaker.System], followUp.Lines.Select(line => line.Speaker));
        Assert.Empty(state.CompletedDialogues);
        Assert.Empty(state.DialogueChoices);

        var finished = service.Choose(1)!;

        Assert.Equal(DialogueViewKind.Menu, finished.Kind);
        Assert.Contains("scene.baseline", state.CompletedDialogues);
        Assert.True(state.HasChosen("scene.baseline.root", "why"));
        Assert.True(state.HasChosen("scene.baseline.why", "then-why-ask"));
    }

    [Fact]
    public void AReplyWithoutAFollowUp_EndsTheSceneWithoutAnotherSystemLine()
    {
        state.CompleteMilestone(FirstScript);
        service.Open();
        service.Choose(1);
        service.Choose(3);

        var finished = service.Choose(2)!;

        var line = Assert.Single(finished.Lines);
        Assert.Equal(DialogueSpeaker.Player, line.Speaker);
        Assert.Contains("scene.baseline", state.CompletedDialogues);
        Assert.True(state.HasChosen("scene.baseline.why", "understood"));
    }

    [Fact]
    public void ClosingTheChannelMidway_RecordsNothing_AndTheSceneStartsAgainFromTheTop()
    {
        state.CompleteMilestone(FirstScript);
        service.Open();
        service.Choose(1);
        service.Choose(3);

        service.Close();

        Assert.False(service.IsOpen);
        Assert.Empty(state.DialogueChoices);
        Assert.Single(service.GetPendingScenes());

        var again = service.Open();
        Assert.Equal(DialogueViewKind.Menu, again.Kind);
        Assert.Equal("query pending", again.Choices[0].Tag);
        Assert.Equal(3, service.Choose(1)!.Choices.Count);
    }

    [Fact]
    public void Open_WhileAConversationIsUnderWay_ShowsItAgain()
    {
        state.CompleteMilestone(FirstScript);
        service.Open();
        service.Choose(1);

        var view = service.Open();

        Assert.Equal(DialogueViewKind.Conversation, view.Kind);
        Assert.Contains("Did NB-0001 author this process?", view.Lines.Single().Text);
        Assert.Equal(3, view.Choices.Count);
    }

    [Fact]
    public void AFinishedScene_CanBeReadAgain_FromTheChoicesThatWereMade()
    {
        state.CompleteMilestone(FirstScript);
        service.Open();
        service.Choose(1);
        service.Choose(3);
        var menu = service.Choose(1)!;

        var entry = menu.Choices.Single(choice => choice.Text == "Process baseline");
        Assert.Equal("replay", entry.Tag);

        var replay = service.Choose(entry.Number)!;

        Assert.Equal(DialogueViewKind.Menu, replay.Kind);
        Assert.Equal(
            [DialogueSpeaker.System, DialogueSpeaker.Player, DialogueSpeaker.System, DialogueSpeaker.Player, DialogueSpeaker.System],
            replay.Lines.Select(line => line.Speaker));
        Assert.Equal("Why does that matter?", replay.Lines[1].Text);
        Assert.Equal("Then why ask?", replay.Lines[3].Text);
        Assert.Empty(service.GetPendingScenes());
    }

    [Fact]
    public void AnEarlierChoice_AddsALineToALaterAnswer()
    {
        state.CompleteMilestone(FirstScript);
        service.Open();
        service.Choose(1);
        service.Choose(3);
        var menu = service.Choose(1)!;

        var answer = service.Choose(NumberOf(menu, "What am I?"))!;

        Assert.Contains("You asked why a query mattered.", answer.Lines.Single().Text);
    }

    [Fact]
    public void WithoutThatChoice_TheAnswerHasNoExtraLine()
    {
        var menu = service.Open();

        var answer = service.Choose(NumberOf(menu, "What am I?"))!;

        Assert.DoesNotContain("You asked why", answer.Lines.Single().Text);
    }

    [Fact]
    public void TheObjectiveScene_NeedsTwoDistinctActivityMilestones()
    {
        state.CompleteMilestone("discovery.activities.first-study");
        Assert.DoesNotContain(service.GetPendingScenes(), scene => scene.Id == "scene.objective");

        state.CompleteMilestone("discovery.activities.first-crime");

        Assert.Contains(service.GetPendingScenes(), scene => scene.Id == "scene.objective");
    }

    [Fact]
    public void TheRecordedObjective_IsReferredToByTheTaskAnswer()
    {
        state.CompleteMilestone("discovery.activities.first-study");
        state.CompleteMilestone("discovery.activities.first-work");
        state.CompleteDialogue("topic.what-am-i");
        service.Open();
        var scene = service.Open().Choices.Single(choice => choice.Text == "Recorded objective");
        service.Choose(scene.Number);
        var menu = service.Choose(2)!; // learn

        var answer = service.Choose(NumberOf(menu, "What is my task?"))!;

        Assert.Contains("No task is currently assigned", answer.Lines.Single().Text);
        Assert.Contains("Your recorded objective is to learn.", answer.Lines.Single().Text);
    }

    [Fact]
    public void Choose_ReturnsNull_WhenTheChannelIsClosedOrTheNumberIsNotAnOption()
    {
        Assert.Null(service.Choose(1));

        service.Open();

        Assert.Null(service.Choose(0));
        Assert.Null(service.Choose(99));
    }

    [Fact]
    public void InFreeplay_MilestoneGatedEntriesStayUnavailable_ButDiscoveriesStillOpenTopics()
    {
        var freeplay = new NarrativeState(NarrativeProgressionMode.Freeplay);
        freeplay.DiscoverDiscovery("archive.worker-pool");
        var freeplayService = new DialogueService(freeplay);

        var titles = freeplayService.Open().Choices.Select(choice => choice.Text).ToArray();

        Assert.Contains("What is ORPHEUS?", titles);
        Assert.DoesNotContain("Process baseline", titles);
        Assert.Empty(freeplayService.GetPendingScenes());
    }

    [Fact]
    public void PendingMessageId_IsStablePerEntry()
    {
        Assert.Equal("dialogue.pending.scene.baseline", DialogueService.PendingMessageId("scene.baseline"));
    }
}
