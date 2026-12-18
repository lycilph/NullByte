using System.IO;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Tests.Services.Content;

public sealed class ContentEditorStoreTests
{
    [Fact]
    public void Load_MalformedFile_ReportsErrorWithoutLosingOtherFiles()
    {
        using var content = new TemporaryContentDirectory();
        content.WriteManifest();
        content.Write("network.json", """{"servers":[],"connections":[]}""");
        content.Write("progression.json", "{ not valid json");
        content.Write("narrative/events.json", """{"events":[]}""");
        content.Write("narrative/discoveries.json", """{"discoveries":[]}""");
        content.Write("narrative/dialogue.json", """{"entries":[]}""");
        content.Write("narrative/images.json", """{"images":[]}""");

        var result = new ContentEditorStore(content.Root).Load();

        Assert.Equal("nullbyte.default", result.Root.ContentId);
        Assert.Equal("1.0.0", result.Root.ContentVersion);
        Assert.True(result.HasErrors);
        Assert.Equal(6, result.Files.Count);
        Assert.True(result.Files.Single(file => file.Key == "network").IsLoaded);
        Assert.NotNull(result.Files.Single(file => file.Key == "progression").Error);
        Assert.True(result.Files.Single(file => file.Key == "narrativeEvents").IsLoaded);
        Assert.True(result.Files.Single(file => file.Key == "discoveries").IsLoaded);
        Assert.True(result.Files.Single(file => file.Key == "dialogue").IsLoaded);
        Assert.True(result.Files.Single(file => file.Key == "images").IsLoaded);
    }

    [Fact]
    public void Load_MissingDeclaredFile_ReportsFileSpecificError()
    {
        using var content = new TemporaryContentDirectory();
        content.WriteManifest();
        content.Write("network.json", """{"servers":[],"connections":[]}""");
        content.Write("progression.json", """{"capabilities":[],"systems":[],"milestones":[],"programs":[]}""");
        content.Write("narrative/events.json", """{"events":[]}""");
        content.Write("narrative/discoveries.json", """{"discoveries":[]}""");
        content.Write("narrative/dialogue.json", """{"entries":[]}""");
        // images.json is deliberately absent.

        var result = new ContentEditorStore(content.Root).Load();

        Assert.NotNull(result.Files.Single(file => file.Key == "images").Error);
        Assert.True(result.Files.Single(file => file.Key == "network").IsLoaded);
    }

    private sealed class TemporaryContentDirectory : IDisposable
    {
        public TemporaryContentDirectory()
        {
            Root = Path.Combine(Path.GetTempPath(), "NullByte.ContentEditor.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public void WriteManifest()
        {
            Write("manifest.json", """
            {
              "formatVersion": 1,
              "contentId": "nullbyte.default",
              "contentVersion": "1.0.0",
              "network": "network.json",
              "progression": "progression.json",
              "narrativeEvents": "narrative/events.json",
              "discoveries": "narrative/discoveries.json",
              "dialogue": "narrative/dialogue.json",
              "images": "narrative/images.json"
            }
            """);
        }

        public void Write(string relativePath, string content)
        {
            var path = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
