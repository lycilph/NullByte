using NullByte.Core.Narrative;
using NullByte.Core.Narrative.Dialogue;

namespace NullByte.Core.Tests.Narrative;

public sealed class DialogueCatalogTests
{
    private static DialogueEntry Topic(string id = "topic.one", string root = "node.one")
        => new(id, DialogueEntryKind.Topic, NarrativeAct.Expansion, "One?", root);

    private static DialogueEntry Scene(string id = "scene.one", string root = "scene.one.root", string? notice = "A query is pending.")
        => new(id, DialogueEntryKind.Scene, NarrativeAct.Expansion, "Scene", root, PendingNotice: notice);

    [Fact]
    public void Default_IsValid_AndEveryMilestoneAndDiscoveryItRefersToExists()
    {
        var narrative = NarrativeContentFactory.CreateDefault();
        var milestones = narrative.Entries.Select(entry => entry.MilestoneId).ToHashSet();
        var discoveries = narrative.Discoveries.Select(discovery => discovery.Id).ToHashSet();

        var conditions = DialogueCatalog.Default.Entries.SelectMany(entry => entry.RequirementList)
            .Concat(DialogueCatalog.Default.Nodes.SelectMany(node => node.AdditionList).Select(addition => addition.When));

        foreach (var condition in conditions)
        {
            switch (condition)
            {
                case MilestoneCondition milestone:
                    Assert.Contains(milestone.MilestoneId, milestones);
                    break;
                case AtLeastMilestonesCondition atLeast:
                    Assert.All(atLeast.MilestoneIds, id => Assert.Contains(id, milestones));
                    break;
                case DiscoveredCondition discovered:
                    Assert.Contains(discovered.DiscoveryId, discoveries);
                    break;
            }
        }
    }

    [Fact]
    public void Default_HasTheThreeScenes_AndEverySceneStartsWithAReply()
    {
        var scenes = DialogueCatalog.Default.Entries.Where(entry => entry.Kind == DialogueEntryKind.Scene).ToArray();

        Assert.Equal(["scene.baseline", "scene.selection", "scene.objective"], scenes.Select(scene => scene.Id));
        Assert.All(scenes, scene => Assert.NotEmpty(DialogueCatalog.Default.GetNode(scene.RootNodeId).ReplyList));
    }

    [Fact]
    public void GetEntry_And_GetNode_ThrowForUnknownIds()
    {
        Assert.Throws<KeyNotFoundException>(() => DialogueCatalog.Default.GetEntry("missing"));
        Assert.Throws<KeyNotFoundException>(() => DialogueCatalog.Default.GetNode("missing"));
    }

    [Fact]
    public void Constructor_RejectsDuplicateEntryIds()
    {
        Assert.Throws<ArgumentException>(() => new DialogueCatalog([Topic(), Topic()], [new("node.one", "Text")]));
    }

    [Fact]
    public void Constructor_RejectsDuplicateNodeIds()
    {
        Assert.Throws<ArgumentException>(() => new DialogueCatalog([Topic()], [new("node.one", "Text"), new("node.one", "Again")]));
    }

    [Fact]
    public void Constructor_RejectsAnEntryThatStartsAtAnUnknownNode()
    {
        Assert.Throws<ArgumentException>(() => new DialogueCatalog([Topic(root: "missing")], [new("node.one", "Text")]));
    }

    [Fact]
    public void Constructor_RejectsAReplyThatLeadsToAnUnknownNode()
    {
        var root = new DialogueNode("scene.one.root", "Question?", [new("yes", "Yes.", "missing")]);

        Assert.Throws<ArgumentException>(() => new DialogueCatalog([Scene()], [root]));
    }

    [Fact]
    public void Constructor_RejectsTwoRepliesWithTheSameId()
    {
        var root = new DialogueNode("scene.one.root", "Question?", [new("yes", "Yes."), new("yes", "Yes!")]);

        Assert.Throws<ArgumentException>(() => new DialogueCatalog([Scene()], [root]));
    }

    [Fact]
    public void Constructor_RejectsANodeNothingCanReach()
    {
        Assert.Throws<ArgumentException>(() => new DialogueCatalog([Topic()], [new("node.one", "Text"), new("node.orphan", "Lost")]));
    }

    [Fact]
    public void Constructor_RejectsASceneWithoutANotice_AndATopicWithOne()
    {
        var root = new DialogueNode("scene.one.root", "Question?", [new("yes", "Yes.")]);

        Assert.Throws<ArgumentException>(() => new DialogueCatalog([Scene(notice: null)], [root]));
        Assert.Throws<ArgumentException>(() => new DialogueCatalog(
            [Topic() with { PendingNotice = "Not allowed." }],
            [new DialogueNode("node.one", "Text")]));
    }

    [Fact]
    public void Constructor_RejectsConditionsThatRefer_ToUnknownEntriesNodesOrReplies()
    {
        var node = new DialogueNode("node.one", "Text");
        var scene = new DialogueNode("scene.one.root", "Question?", [new("yes", "Yes.")]);

        Assert.Throws<ArgumentException>(() => new DialogueCatalog(
            [Topic() with { Requires = [DialogueCondition.Completed("missing")] }], [node]));
        Assert.Throws<ArgumentException>(() => new DialogueCatalog(
            [Topic() with { Requires = [DialogueCondition.Chose("missing", "yes")] }], [node]));
        Assert.Throws<ArgumentException>(() => new DialogueCatalog(
            [Topic() with { Requires = [DialogueCondition.Chose("scene.one.root", "missing")] }, Scene()], [node, scene]));
        Assert.Throws<ArgumentException>(() => new DialogueCatalog(
            [Topic() with { Requires = [DialogueCondition.AtLeastMilestones(3, "a", "b")] }], [node]));
    }
}
