using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Graphs;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class DialogueGraphTests
{
    [Fact]
    public void ProjectEntries_CheckedInContent_ShowsRequirementsAndConditionEdges()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);

        var projection = DialogueGraphProjector.ProjectEntries(workspace);

        Assert.Equal(10, projection.Nodes.Count(node => !node.IsMissingReference));
        Assert.DoesNotContain(projection.Nodes, node => node.IsMissingReference);
        Assert.Contains(projection.Edges, edge =>
            projection.Nodes.Single(node => node.Id == edge.SourceId).DefinitionId == "topic.what-am-i" &&
            projection.Nodes.Single(node => node.Id == edge.TargetId).DefinitionId == "topic.what-is-my-task" &&
            edge.Label == "entry completed");
        var choice = Assert.Single(projection.Edges, edge =>
            projection.Nodes.Single(node => node.Id == edge.SourceId).DefinitionId == "scene.baseline" &&
            projection.Nodes.Single(node => node.Id == edge.TargetId).DefinitionId == "topic.what-am-i" &&
            edge.Label == "choice: why");
        Assert.Contains("/additions/0/condition", choice.JsonPath ?? string.Empty, StringComparison.Ordinal);
        Assert.All(projection.Edges, edge => Assert.False(edge.IsInvalid));
    }

    [Fact]
    public void ProjectEntries_MissingReference_CreatesPlaceholderAndInvalidEdge()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogues = ReadDialogues(workspace);
        var entry = Assert.IsType<ContentJsonObject>(dialogues.Items[0].Value);
        entry.Set("requirements", new ContentJsonObject()
            .Set("type", ContentJsonScalar.FromString("dialogueEntryCompleted"))
            .Set("entryId", ContentJsonScalar.FromString("missing.entry")));

        var projection = DialogueGraphProjector.ProjectEntries(workspace);

        Assert.Contains(projection.Nodes, node => node.IsMissingReference && node.Label == "missing.entry");
        Assert.Contains(projection.Edges, edge => edge.IsInvalid && edge.Label == "entry completed");
    }

    [Fact]
    public void OpenConversation_ProjectsTreeAndBackRestoresEntrySelection()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        var scene = graph.Nodes.Single(node => node.DefinitionId == "scene.baseline");

        graph.OpenConversationCommand.Execute(scene);

        Assert.True(graph.IsTreeLevel);
        Assert.False(graph.IsEntryLevel);
        Assert.Equal(5, graph.Nodes.Count);
        var root = graph.Nodes.Single(node => node.Definition.Badge == "ROOT");
        Assert.Equal("scene.baseline.root", root.Label);
        Assert.Same(root, graph.SelectedNode);
        Assert.Contains(graph.Edges, edge =>
            edge.SourceNode.Label == "scene.baseline.root" &&
            edge.TargetNode.Label == "scene.baseline.yes" &&
            edge.Label == "Yes.");
        var why = graph.Nodes.Single(node => node.Label == "scene.baseline.why");
        var terminal = Assert.Single(why.Attachments);
        Assert.Equal("Understood.", terminal.Label);

        graph.BackToEntryGraphCommand.Execute(null);

        Assert.True(graph.IsEntryLevel);
        Assert.Equal(scene.Id, graph.SelectedNode?.Id);
    }

    [Fact]
    public void DrawEntryRequirement_WrapsExistingRequirementInAllOfAndRejectsDuplicates()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        var source = graph.Nodes.Single(node => node.DefinitionId == "topic.what-are-you");
        var target = graph.Nodes.Single(node => node.DefinitionId == "topic.what-is-my-task");

        graph.StartConnection(source.OutputConnector);
        graph.CompleteConnection(target.InputConnector);

        var targetEntry = ReadEntry(workspace, "topic.what-is-my-task");
        var requirements = Assert.IsType<ContentJsonObject>(targetEntry.Get("requirements"));
        Assert.Equal("allOf", ContentGraphJsonString(requirements, "type"));
        var conditions = Assert.IsType<ContentJsonArray>(requirements.Get("conditions"));
        Assert.Equal(2, conditions.Items.Count);
        Assert.Equal("dialogueEntryCompleted", ContentGraphJsonString(
            Assert.IsType<ContentJsonObject>(conditions.Items[0].Value), "type"));
        var drawn = Assert.IsType<ContentJsonObject>(conditions.Items[1].Value);
        Assert.Equal("dialogueEntryCompleted", ContentGraphJsonString(drawn, "type"));
        Assert.Equal("topic.what-are-you", ContentGraphJsonString(drawn, "entryId"));
        Assert.Contains(graph.Edges, edge =>
            edge.SourceNode.DefinitionId == "topic.what-are-you" &&
            edge.TargetNode.DefinitionId == "topic.what-is-my-task" &&
            edge.Label == "entry completed");

        graph.StartConnection(source.OutputConnector);
        graph.CompleteConnection(target.InputConnector);
        Assert.Equal(2, ((ContentJsonArray)requirements.Get("conditions")!).Items.Count);
        Assert.Contains("already exists", graph.StatusMessage, StringComparison.OrdinalIgnoreCase);

        graph.StartConnection(source.OutputConnector);
        graph.CompleteConnection(source.InputConnector);
        Assert.Contains("cannot require itself", graph.StatusMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, dialogs.ConfirmCount);
    }

    [Fact]
    public async Task DeleteRequirementEdge_RemovesConditionAndClearsEmptyRequirements()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        var edge = graph.Edges.Single(item =>
            item.SourceNode.DefinitionId == "topic.what-am-i" &&
            item.TargetNode.DefinitionId == "topic.what-is-my-task");
        graph.SelectEdge(edge);

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        var targetEntry = ReadEntry(workspace, "topic.what-is-my-task");
        Assert.Null(targetEntry.Get("requirements"));
        Assert.Equal(0, dialogs.ConfirmCount);
        Assert.DoesNotContain(graph.Edges, item => item.Id == edge.Id);
        Assert.Null(graph.SelectedEdge);
    }

    [Fact]
    public async Task DeleteRequirementEdge_InsideAllOf_PreservesSiblingCondition()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var target = ReadEntry(workspace, "topic.what-is-my-task");
        target.Set("requirements", new ContentJsonObject()
            .Set("type", ContentJsonScalar.FromString("allOf"))
            .Set("conditions", new ContentJsonArray()
                .Add(new ContentJsonObject()
                    .Set("type", ContentJsonScalar.FromString("dialogueEntryCompleted"))
                    .Set("entryId", ContentJsonScalar.FromString("topic.what-am-i")))
                .Add(new ContentJsonObject()
                    .Set("type", ContentJsonScalar.FromString("discoveryRead"))
                    .Set("discoveryId", ContentJsonScalar.FromString("archive.worker-pool")))));
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        var edge = graph.Edges.Single(item =>
            item.SourceNode.DefinitionId == "topic.what-am-i" &&
            item.TargetNode.DefinitionId == "topic.what-is-my-task");
        graph.SelectEdge(edge);

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        var requirements = Assert.IsType<ContentJsonObject>(ReadEntry(workspace, "topic.what-is-my-task").Get("requirements"));
        Assert.Equal("allOf", ContentGraphJsonString(requirements, "type"));
        var remaining = Assert.Single(Assert.IsType<ContentJsonArray>(requirements.Get("conditions")).Items);
        Assert.Equal("discoveryRead", ContentGraphJsonString(Assert.IsType<ContentJsonObject>(remaining.Value), "type"));
        Assert.DoesNotContain(viewModel.Diagnostics, diagnostic => diagnostic.IsError);
    }

    [Fact]
    public async Task DeleteAdditionEdge_ConfirmsAndRemovesOwningAddition()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        var edge = graph.Edges.Single(item =>
            item.SourceNode.DefinitionId == "scene.baseline" &&
            item.TargetNode.DefinitionId == "topic.what-am-i" &&
            item.Label == "choice: why");
        graph.SelectEdge(edge);

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(1, dialogs.ConfirmCount);
        Assert.Contains("baseline-why", Assert.Single(dialogs.Messages), StringComparison.Ordinal);
        var targetEntry = ReadEntry(workspace, "topic.what-am-i");
        var node = Assert.IsType<ContentJsonObject>(Assert.IsType<ContentJsonArray>(targetEntry.Get("nodes")).Items[0].Value);
        Assert.Empty(Assert.IsType<ContentJsonArray>(node.Get("additions")).Items);
        Assert.DoesNotContain(graph.Edges, item => item.Id == edge.Id);
    }

    [Fact]
    public void DragReplyToExistingNode_CreatesReplyEdge()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        graph.OpenConversationCommand.Execute(graph.Nodes.Single(node => node.DefinitionId == "scene.baseline"));
        var source = graph.Nodes.Single(node => node.Label == "scene.baseline.root");
        var target = graph.Nodes.Single(node => node.Label == "scene.baseline.yes");
        var before = graph.Edges.Count;

        graph.StartConnection(source.OutputConnector);
        graph.CompleteConnection(target.InputConnector);

        Assert.Equal(before + 1, graph.Edges.Count);
        var root = ReadConversationNode(workspace, "scene.baseline", "scene.baseline.root");
        var replies = Assert.IsType<ContentJsonArray>(root.Get("replies"));
        var created = Assert.IsType<ContentJsonObject>(replies.Items[^1].Value);
        Assert.Equal("reply", ContentGraphJsonString(created, "id"));
        Assert.Equal("New reply", ContentGraphJsonString(created, "text"));
        Assert.Equal("scene.baseline.yes", ContentGraphJsonString(created, "nextNodeId"));
        Assert.NotNull(graph.SelectedEdge);
        Assert.Equal("New reply", graph.SelectedEdge!.Label);
    }

    [Fact]
    public void DragReplyToEmptyCanvas_CreatesNodeAndReplyAtDropPoint()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        graph.OpenConversationCommand.Execute(graph.Nodes.Single(node => node.DefinitionId == "scene.baseline"));
        var source = graph.Nodes.Single(node => node.Label == "scene.baseline.root");
        var beforeNodes = graph.Nodes.Count;
        var dropPoint = new ContentGraphPoint(500, 620);

        graph.StartConnection(source.OutputConnector);
        graph.CompleteConnectionOnEmpty(dropPoint);

        Assert.Equal(beforeNodes + 1, graph.Nodes.Count);
        var entry = ReadEntry(workspace, "scene.baseline");
        var nodes = Assert.IsType<ContentJsonArray>(entry.Get("nodes"));
        var createdNode = Assert.IsType<ContentJsonObject>(nodes.Items[^1].Value);
        var createdNodeId = ContentGraphJsonString(createdNode, "id");
        Assert.False(string.IsNullOrWhiteSpace(createdNodeId));
        Assert.Equal("New node", ContentGraphJsonString(createdNode, "text"));
        var createdNodeViewModel = graph.Nodes.Single(node => node.Label == createdNodeId);
        Assert.Same(createdNodeViewModel, graph.SelectedNode);
        Assert.Equal(dropPoint, createdNodeViewModel.LocationPoint);
        var root = ReadConversationNode(workspace, "scene.baseline", "scene.baseline.root");
        var rootReplies = Assert.IsType<ContentJsonArray>(root.Get("replies"));
        var reply = Assert.IsType<ContentJsonObject>(rootReplies.Items[^1].Value);
        Assert.Equal(createdNodeId, ContentGraphJsonString(reply, "nextNodeId"));
    }

    [Fact]
    public async Task SelectReply_EditsTextAndDeletesReplyWithoutReferences()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        graph.OpenConversationCommand.Execute(graph.Nodes.Single(node => node.DefinitionId == "scene.baseline"));
        var edge = graph.Edges.Single(item =>
            item.SourceNode.Label == "scene.baseline.root" &&
            item.TargetNode.Label == "scene.baseline.define");
        graph.SelectEdge(edge);

        Assert.NotNull(graph.DefinitionEditor);
        var text = graph.DefinitionEditor!.FindField("text")!;
        text.Value = "Define it precisely.";
        Assert.Null(text.Error);
        var defineReply = ReadReply(workspace, "scene.baseline", "scene.baseline.root", "define");
        Assert.Equal("Define it precisely.", ContentGraphJsonString(defineReply, "text"));
        Assert.Equal("Define it precisely.", graph.Edges.Single(item => item.Id == edge.Id).Label);

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(0, dialogs.ConfirmCount);
        var root = ReadConversationNode(workspace, "scene.baseline", "scene.baseline.root");
        var replies = Assert.IsType<ContentJsonArray>(root.Get("replies"));
        Assert.DoesNotContain(replies.Items, item =>
            item.Value is ContentJsonObject obj && ContentGraphJsonString(obj, "id") == "define");
    }

    [Fact]
    public async Task DeleteTerminalReplyAttachment_CleansChoiceConditionReferences()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        graph.OpenConversationCommand.Execute(graph.Nodes.Single(node => node.DefinitionId == "scene.baseline"));
        var whyNode = graph.Nodes.Single(node => node.Label == "scene.baseline.why");
        var attachment = Assert.Single(whyNode.Attachments);
        graph.SelectAttachment(attachment);

        Assert.NotNull(graph.DefinitionEditor);
        Assert.Equal("Understood.", graph.DefinitionEditor!.FindField("text")!.Value);
        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Contains(graph.Nodes, node => node.Label == "scene.baseline.why");
        Assert.DoesNotContain(graph.Nodes.Single(node => node.Label == "scene.baseline.why").Attachments, item => item.Id == attachment.Id);
    }

    [Fact]
    public async Task DeleteReply_WithChoiceReferences_ConfirmsAndRemovesReferencingAddition()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        graph.OpenConversationCommand.Execute(graph.Nodes.Single(node => node.DefinitionId == "scene.baseline"));
        var edge = graph.Edges.Single(item =>
            item.SourceNode.Label == "scene.baseline.root" &&
            item.TargetNode.Label == "scene.baseline.why");
        graph.SelectEdge(edge);

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(1, dialogs.ConfirmCount);
        Assert.Contains("baseline-why", Assert.Single(dialogs.Messages), StringComparison.Ordinal);
        var root = ReadConversationNode(workspace, "scene.baseline", "scene.baseline.root");
        Assert.DoesNotContain(Assert.IsType<ContentJsonArray>(root.Get("replies")).Items, item =>
            item.Value is ContentJsonObject obj && ContentGraphJsonString(obj, "id") == "why");
        var targetEntry = ReadEntry(workspace, "topic.what-am-i");
        var node = Assert.IsType<ContentJsonObject>(Assert.IsType<ContentJsonArray>(targetEntry.Get("nodes")).Items[0].Value);
        Assert.Empty(Assert.IsType<ContentJsonArray>(node.Get("additions")).Items);
    }

    [Fact]
    public async Task DeleteEntry_WithReferences_ConfirmsAndCleansDialoguesAndRules()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        AddRuleReferencesToEntry(workspace, "topic.what-am-i");
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        graph.SelectNode(graph.Nodes.Single(node => node.DefinitionId == "topic.what-am-i"));

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(1, dialogs.ConfirmCount);
        var message = Assert.Single(dialogs.Messages);
        Assert.Contains("topic.what-is-my-task", message, StringComparison.Ordinal);
        Assert.Contains("Requirement in rule", message, StringComparison.Ordinal);
        Assert.Contains("queueDialogueScene", message, StringComparison.Ordinal);
        Assert.DoesNotContain(ReadDialogues(workspace).Items, item =>
            item.Value is ContentJsonObject obj && ContentGraphJsonString(obj, "id") == "topic.what-am-i");
        var dependent = ReadEntry(workspace, "topic.what-is-my-task");
        Assert.Null(dependent.Get("requirements"));
        var rule = ReadRule(workspace, "rules.test-dialogue-refs");
        Assert.Null(rule.Get("requirements"));
        Assert.Empty(Assert.IsType<ContentJsonArray>(rule.Get("effects")).Items);
        Assert.DoesNotContain(viewModel.Diagnostics, diagnostic => diagnostic.IsError);
    }

    [Fact]
    public async Task DeleteTreeNode_RemovesIncomingRepliesAndCleansReferences()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        graph.OpenConversationCommand.Execute(graph.Nodes.Single(node => node.DefinitionId == "scene.baseline"));
        graph.SelectNode(graph.Nodes.Single(node => node.Label == "scene.baseline.why"));

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(1, dialogs.ConfirmCount);
        var message = Assert.Single(dialogs.Messages);
        Assert.Contains("scene.baseline.why", message, StringComparison.Ordinal);
        Assert.Contains("baseline-why", message, StringComparison.Ordinal);
        var entry = ReadEntry(workspace, "scene.baseline");
        var nodes = Assert.IsType<ContentJsonArray>(entry.Get("nodes"));
        Assert.DoesNotContain(nodes.Items, item =>
            item.Value is ContentJsonObject obj && ContentGraphJsonString(obj, "id") == "scene.baseline.why");
        var root = ReadConversationNode(workspace, "scene.baseline", "scene.baseline.root");
        Assert.DoesNotContain(Assert.IsType<ContentJsonArray>(root.Get("replies")).Items, item =>
            item.Value is ContentJsonObject obj && ContentGraphJsonString(obj, "id") == "why");
        var targetEntry = ReadEntry(workspace, "topic.what-am-i");
        var node = Assert.IsType<ContentJsonObject>(Assert.IsType<ContentJsonArray>(targetEntry.Get("nodes")).Items[0].Value);
        Assert.Empty(Assert.IsType<ContentJsonArray>(node.Get("additions")).Items);
    }

    [Fact]
    public async Task DeleteRootNode_BlockedWhileOtherNodesRemain()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        graph.OpenConversationCommand.Execute(graph.Nodes.Single(node => node.DefinitionId == "scene.baseline"));
        graph.SelectNode(graph.Nodes.Single(node => node.Definition.Badge == "ROOT"));
        var before = ReadEntry(workspace, "scene.baseline").Clone();

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.Equal(0, dialogs.ConfirmCount);
        Assert.Contains("root node cannot be deleted", graph.StatusMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            ContentGraphJsonString(ReadEntry(workspace, "scene.baseline"), "rootNodeId"),
            ContentGraphJsonString(before, "rootNodeId"));
        Assert.Equal(5, Assert.IsType<ContentJsonArray>(ReadEntry(workspace, "scene.baseline").Get("nodes")).Items.Count);
    }

    [Fact]
    public async Task SetAsRoot_UpdatesRootAndBadge()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        graph.OpenConversationCommand.Execute(graph.Nodes.Single(node => node.DefinitionId == "scene.baseline"));
        var why = graph.Nodes.Single(node => node.Label == "scene.baseline.why");
        graph.SelectNode(why);

        graph.SetAsRootCommand.Execute(null);

        Assert.Equal("scene.baseline.why", ContentGraphJsonString(ReadEntry(workspace, "scene.baseline"), "rootNodeId"));
        Assert.Equal("ROOT", graph.SelectedNode!.Definition.Badge);
        Assert.DoesNotContain(viewModel.Diagnostics, diagnostic => diagnostic.IsError);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task CreateAndDuplicateEntry_SetsRootNodeAndUniqueEntryId()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        var before = ReadDialogues(workspace).Items.Count;

        graph.CreateNodeCommand.Execute(null);

        Assert.Equal(before + 1, ReadDialogues(workspace).Items.Count);
        Assert.NotNull(graph.SelectedNode);
        var created = ReadEntry(workspace, graph.SelectedNode!.DefinitionId!);
        var nodes = Assert.IsType<ContentJsonArray>(created.Get("nodes"));
        var rootNode = Assert.IsType<ContentJsonObject>(Assert.Single(nodes.Items).Value);
        var rootNodeId = ContentGraphJsonString(rootNode, "id");
        Assert.False(string.IsNullOrWhiteSpace(rootNodeId));
        Assert.Equal(rootNodeId, ContentGraphJsonString(created, "rootNodeId"));

        graph.DuplicateNodeCommand.Execute(null);

        Assert.Equal(before + 2, ReadDialogues(workspace).Items.Count);
        Assert.NotNull(graph.SelectedNode);
        Assert.NotEqual(created, ReadEntry(workspace, graph.SelectedNode!.DefinitionId!));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task DeleteOnlyNodeOfEntry_RemovesEntryAndReturnsToEntryLevel()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var dialogs = new RecordingDialogService();
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault(), dialogs);
        viewModel.SelectedContentType = viewModel.ContentTypes.Single(item =>
            item.Registration.Identifier == "narrative.dialogues");
        var graph = Assert.IsType<DialogueGraphEditorViewModel>(viewModel.ActiveGraph);
        graph.CreateNodeCommand.Execute(null);
        var entryId = graph.SelectedNode!.DefinitionId!;
        graph.OpenConversationCommand.Execute(graph.SelectedNode);
        var root = graph.Nodes.Single(node => node.Definition.Badge == "ROOT");
        graph.SelectNode(root);

        await graph.DeleteSelectionCommand.ExecuteAsync(null);

        Assert.True(graph.IsEntryLevel);
        Assert.DoesNotContain(ReadDialogues(workspace).Items, item =>
            item.Value is ContentJsonObject obj && ContentGraphJsonString(obj, "id") == entryId);
        Assert.Equal(0, dialogs.ConfirmCount);
    }

    private static ContentJsonArray ReadDialogues(ContentPackWorkspace workspace) =>
        Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("narrative.dialogues")!.Root).Get("dialogues"));

    private static ContentJsonObject ReadEntry(ContentPackWorkspace workspace, string entryId) =>
        ReadDialogues(workspace).Items
            .Select(item => item.Value)
            .OfType<ContentJsonObject>()
            .Single(entry => ContentGraphJsonString(entry, "id") == entryId);

    private static ContentJsonObject ReadConversationNode(ContentPackWorkspace workspace, string entryId, string nodeId) =>
        Assert.IsType<ContentJsonArray>(ReadEntry(workspace, entryId).Get("nodes")).Items
            .Select(item => item.Value)
            .OfType<ContentJsonObject>()
            .Single(node => ContentGraphJsonString(node, "id") == nodeId);

    private static ContentJsonObject ReadReply(ContentPackWorkspace workspace, string entryId, string nodeId, string replyId) =>
        Assert.IsType<ContentJsonArray>(ReadConversationNode(workspace, entryId, nodeId).Get("replies")).Items
            .Select(item => item.Value)
            .OfType<ContentJsonObject>()
            .Single(reply => ContentGraphJsonString(reply, "id") == replyId);

    private static ContentJsonObject ReadRule(ContentPackWorkspace workspace, string ruleId) =>
        Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("eventRules")!.Root).Get("rules")).Items
            .Select(item => item.Value)
            .OfType<ContentJsonObject>()
            .Single(rule => ContentGraphJsonString(rule, "id") == ruleId);

    private static void AddRuleReferencesToEntry(ContentPackWorkspace workspace, string entryId)
    {
        var rules = Assert.IsType<ContentJsonArray>(
            Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("eventRules")!.Root).Get("rules"));
        var rule = new ContentJsonObject()
            .Set("id", ContentJsonScalar.FromString("rules.test-dialogue-refs"))
            .Set("trigger", new ContentJsonObject().Set("events", new ContentJsonArray()
                .Add(new ContentJsonObject().Set("event", ContentJsonScalar.FromString("StatusInspected")))))
            .Set("lifetime", ContentJsonScalar.FromString("run"))
            .Set("requirements", new ContentJsonObject()
                .Set("type", ContentJsonScalar.FromString("dialogueEntryCompleted"))
                .Set("entryId", ContentJsonScalar.FromString(entryId)))
            .Set("effects", new ContentJsonArray().Add(new ContentJsonObject()
                .Set("type", ContentJsonScalar.FromString("queueDialogueScene"))
                .Set("entryId", ContentJsonScalar.FromString(entryId))));
        rules.Add(rule);
    }

    private static string? ContentGraphJsonString(ContentJsonObject obj, string property) =>
        obj.Get(property) is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar ? scalar.StringValue : null;
}
