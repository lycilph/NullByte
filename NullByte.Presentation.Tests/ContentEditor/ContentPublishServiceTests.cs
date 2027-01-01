using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ContentPublishServiceTests
{
    [Fact]
    public void Publish_ValidEditedPack_StagesValidatesActivatesAndPreservesAssets()
    {
        using var content = new TemporaryContent();
        var assetBytes = new byte[] { 0, 1, 2, 3, 250 };
        var assetPath = content.FilePath("images/publish-asset.bin");
        Directory.CreateDirectory(Path.GetDirectoryName(assetPath)!);
        File.WriteAllBytes(assetPath, assetBytes);
        var workspace = ContentPackWorkspace.Load(content.Path);
        var balance = Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("balance")!.Root);
        balance.Set("hackBalanceFactor", ContentJsonScalar.FromNumber(241));

        var result = workspace.Publish();

        Assert.Equal(workspace.RootPath, result.ContentRoot);
        Assert.Equal(workspace.Documents.Count, result.DocumentCount);
        Assert.True(result.PreservedFileCount >= 1);
        Assert.False(workspace.HasUnsavedChanges);
        Assert.Equal(assetBytes, File.ReadAllBytes(assetPath));
        Assert.Contains(
            "\"hackBalanceFactor\": 241",
            File.ReadAllText(content.FilePath("balance.json")),
            StringComparison.Ordinal);
        Assert.Contains(
            "// Hacking chance",
            File.ReadAllText(content.FilePath("balance.json")),
            StringComparison.Ordinal);
        Assert.Equal(241d, new ContentLoader().Load(content.Path).Balance.HackBalanceFactor);
        Assert.Empty(FindSiblingTemporaryDirectories(content.Path));
    }

    [Fact]
    public void Publish_InvalidEditedPack_ThrowsAndLeavesActivePackUnchanged()
    {
        using var content = new TemporaryContent();
        var assetPath = content.FilePath("images/invalid-publish-asset.bin");
        Directory.CreateDirectory(Path.GetDirectoryName(assetPath)!);
        File.WriteAllBytes(assetPath, [9, 8, 7]);
        var originalBalance = File.ReadAllText(content.FilePath("balance.json"));
        var workspace = ContentPackWorkspace.Load(content.Path);
        var balance = Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("balance")!.Root);
        balance.Set("hackBalanceFactor", ContentJsonScalar.FromNumber(-1));

        var exception = Assert.Throws<ContentPublishException>(() => workspace.Publish());

        Assert.NotEmpty(exception.Diagnostics);
        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.SourceFile == "balance.json" &&
            diagnostic.JsonPath == "/hackBalanceFactor" &&
            diagnostic.Severity == ContentDiagnosticSeverity.Error);
        Assert.Equal(originalBalance, File.ReadAllText(content.FilePath("balance.json")));
        Assert.Equal([9, 8, 7], File.ReadAllBytes(assetPath));
        Assert.True(workspace.HasUnsavedChanges);
        Assert.Empty(FindSiblingTemporaryDirectories(content.Path));
        Assert.Equal(240d, new ContentLoader().Load(content.Path).Balance.HackBalanceFactor);
    }

    [Fact]
    public void Publish_CrossContentError_IsBlockedBeforeAnyStagedWrite()
    {
        using var content = new TemporaryContent();
        var originalEventRules = File.ReadAllText(content.FilePath("event-rules.json"));
        var workspace = ContentPackWorkspace.Load(content.Path);
        var rulesRoot = Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("eventRules")!.Root);
        var rules = Assert.IsType<ContentJsonArray>(rulesRoot.Get("rules"));
        var firstRule = Assert.IsType<ContentJsonObject>(rules.Items[0].Value);
        var effects = Assert.IsType<ContentJsonArray>(firstRule.Get("effects"));
        var firstEffect = Assert.IsType<ContentJsonObject>(effects.Items[0].Value);
        firstEffect.Set("unlockId", ContentJsonScalar.FromString("missing.unlock"));

        var exception = Assert.Throws<ContentPublishException>(() => workspace.Publish());

        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.SourceFile == "event-rules.json" &&
            diagnostic.DefinitionId == "tutorial.status.used" &&
            diagnostic.JsonPath == "/rules/0/effects/0/unlockId");
        Assert.Equal(originalEventRules, File.ReadAllText(content.FilePath("event-rules.json")));
        Assert.Empty(FindSiblingTemporaryDirectories(content.Path));
    }

    [Fact]
    public void PublishService_DirectInvalidDocuments_ValidatesStagedPackAndLeavesActivePack()
    {
        using var content = new TemporaryContent();
        var originalBalance = File.ReadAllText(content.FilePath("balance.json"));
        var workspace = ContentPackWorkspace.Load(content.Path);
        var balance = Assert.IsType<ContentJsonObject>(workspace.FindDocumentBySection("balance")!.Root);
        balance.Set("hackBalanceFactor", ContentJsonScalar.FromNumber(-5));
        var documents = workspace.Documents.ToDictionary(
            document => document.RelativePath,
            document => document.Serialize(),
            StringComparer.OrdinalIgnoreCase);

        var exception = Assert.Throws<ContentPublishException>(() =>
            ContentPublishService.Publish(content.Path, documents, TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.SourceFile == "balance.json" &&
            diagnostic.JsonPath == "/hackBalanceFactor");
        Assert.Equal(originalBalance, File.ReadAllText(content.FilePath("balance.json")));
        Assert.Empty(FindSiblingTemporaryDirectories(content.Path));
    }

    [Fact]
    public void Load_InterruptedPublish_RestoresPreviousPackAndCleansStaleStages()
    {
        using var content = new TemporaryContent();
        var root = content.Path;
        var parent = Path.GetDirectoryName(root)!;
        var name = Path.GetFileName(root);
        var previous = Path.Combine(parent, $".{name}.previous");
        var stage = Path.Combine(parent, $".{name}.stage-stale");
        Directory.CreateDirectory(stage);
        File.WriteAllText(Path.Combine(stage, "partial.json"), "{}");
        Directory.Move(root, previous);

        var setup = new ContentLoader().Load(root);

        Assert.Equal(50, setup.Servers.Length);
        Assert.True(Directory.Exists(root));
        Assert.False(Directory.Exists(previous));
        Assert.False(Directory.Exists(stage));
    }

    [Fact]
    public async Task HostPublish_Warnings_RequireExplicitConfirmation()
    {
        using var content = new TemporaryContent();
        var dialogs = new FakeDialogService();
        var host = new ContentEditorHostViewModel(content.Path, dialogs: dialogs);
        host.OpenCommand.Execute(null);
        var editor = host.Editor!;
        var rulesRoot = Assert.IsType<ContentJsonObject>(
            editor.Workspace.FindDocumentBySection("eventRules")!.Root);
        var rules = Assert.IsType<ContentJsonArray>(rulesRoot.Get("rules"));
        var milestoneRule = rules.Items
            .Select(item => Assert.IsType<ContentJsonObject>(item.Value))
            .Single(rule => ReadString(rule, "id") == "tutorial.expansion.first-cloud-server");
        milestoneRule.Set("repeatable", ContentJsonScalar.FromBoolean(true));
        editor.ValidateCommand.Execute(null);
        Assert.True(editor.HasWarnings);
        Assert.False(editor.HasErrors);

        dialogs.Results.Enqueue(false);
        await host.PublishCommand.ExecuteAsync(null);

        Assert.Equal(1, dialogs.Calls);
        Assert.Contains("warning", dialogs.LastMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cancelled", host.PublishStatus, StringComparison.OrdinalIgnoreCase);
        Assert.True(editor.HasUnsavedChanges);

        dialogs.Results.Enqueue(true);
        await host.PublishCommand.ExecuteAsync(null);

        Assert.Equal(2, dialogs.Calls);
        Assert.Contains("Published", host.PublishStatus, StringComparison.OrdinalIgnoreCase);
        Assert.False(editor.HasUnsavedChanges);
        Assert.True(new ContentLoader().Load(content.Path)
            .Content.FindRule("tutorial.expansion.first-cloud-server")!.Repeatable);
        Assert.Empty(FindSiblingTemporaryDirectories(content.Path));
    }

    [Fact]
    public async Task HostClose_DirtyEditor_RequiresConfirmationAndCancellingPreservesState()
    {
        using var content = new TemporaryContent();
        var dialogs = new FakeDialogService();
        var host = new ContentEditorHostViewModel(content.Path, dialogs: dialogs);
        host.OpenCommand.Execute(null);
        var balance = Assert.IsType<ContentJsonObject>(
            host.Editor!.Workspace.FindDocumentBySection("balance")!.Root);
        balance.Set("hackBalanceFactor", ContentJsonScalar.FromNumber(242));

        Assert.True(host.Editor.HasUnsavedChanges);
        dialogs.Results.Enqueue(false);
        await host.CloseCommand.ExecuteAsync(null);

        Assert.True(host.IsOpen);
        Assert.True(host.Editor.HasUnsavedChanges);
        Assert.Equal(1, dialogs.Calls);

        dialogs.Results.Enqueue(true);
        await host.CloseCommand.ExecuteAsync(null);

        Assert.False(host.IsOpen);
        Assert.NotNull(host.Editor);
        Assert.Equal(2, dialogs.Calls);
    }

    private static string? ReadString(ContentJsonObject obj, string property) =>
        obj.Get(property) is ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar
            ? scalar.StringValue
            : null;

    private static IReadOnlyList<string> FindSiblingTemporaryDirectories(string contentRoot)
    {
        var root = Path.GetFullPath(contentRoot);
        var parent = Path.GetDirectoryName(root)!;
        var name = Path.GetFileName(root);
        return Directory.Exists(parent)
            ? Directory.EnumerateDirectories(parent)
                .Where(directory =>
                {
                    var entry = Path.GetFileName(directory);
                    return entry.StartsWith($".{name}.stage-", StringComparison.Ordinal) ||
                        string.Equals(entry, $".{name}.previous", StringComparison.Ordinal);
                })
                .ToArray()
            : [];
    }
}
