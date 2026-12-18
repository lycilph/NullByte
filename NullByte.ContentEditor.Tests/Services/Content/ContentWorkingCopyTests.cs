using NullByte.ContentEditor.Services.Content;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Tests.Services.Content;

public sealed class ContentWorkingCopyTests
{
    [Fact]
    public void MarkItemDirty_DiscardFile_RestoresOriginalAndClearsDirtyState()
    {
        var original = new TestDefinition("original");
        var loadResult = new ContentEditorLoadResult(
            new ContentEditorRoot("C:/Content", "nullbyte.default", "1.0.0"),
            [new ContentFileSnapshot("network", "C:/Content/network.json", original, null)]);
        var workingCopy = new ContentWorkingCopy(loadResult);
        var file = workingCopy.GetFile("network");

        file.MarkItemDirty("n00dles");

        Assert.True(file.IsDirty);
        Assert.True(workingCopy.HasChanges);
        Assert.Contains("n00dles", file.DirtyItemIds);

        workingCopy.DiscardFile("network");

        Assert.False(file.IsDirty);
        Assert.False(workingCopy.HasChanges);
        Assert.Empty(file.DirtyItemIds);
        Assert.Same(original, file.CurrentDefinition);
    }

    [Fact]
    public void ReplaceDefinition_MarksFileDirtyAndTracksItem()
    {
        var loadResult = new ContentEditorLoadResult(
            new ContentEditorRoot("C:/Content", "nullbyte.default", "1.0.0"),
            [new ContentFileSnapshot("network", "C:/Content/network.json", new TestDefinition("before"), null)]);
        var workingCopy = new ContentWorkingCopy(loadResult);
        var replacement = new TestDefinition("after");

        workingCopy.GetFile("network").ReplaceDefinition(replacement, "n00dles");

        Assert.True(workingCopy.GetFile("network").IsDirty);
        Assert.Equal(1, workingCopy.DirtyFileCount);
        Assert.Same(replacement, workingCopy.GetFile("network").CurrentDefinition);
    }

    [Fact]
    public void DiscardAll_ClearsEveryDirtyFile()
    {
        var loadResult = new ContentEditorLoadResult(
            new ContentEditorRoot("C:/Content", "nullbyte.default", "1.0.0"),
            [
                new ContentFileSnapshot("network", "C:/Content/network.json", new TestDefinition("network"), null),
                new ContentFileSnapshot("progression", "C:/Content/progression.json", new TestDefinition("progression"), null)
            ]);
        var workingCopy = new ContentWorkingCopy(loadResult);
        workingCopy.GetFile("network").MarkItemDirty("n00dles");
        workingCopy.GetFile("progression").MarkItemDirty("first-hack");

        workingCopy.DiscardAll();

        Assert.False(workingCopy.HasChanges);
        Assert.All(workingCopy.Files.Values, file => Assert.False(file.IsDirty));
    }

    private sealed record TestDefinition(string Value);
}
