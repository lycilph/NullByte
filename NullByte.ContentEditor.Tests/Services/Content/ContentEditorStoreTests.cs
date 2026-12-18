using System.IO;
using System.Text.Json;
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

    [Fact]
    public void PublishFile_ValidDefinition_ReplacesDeclaredFileWithIndentedWebJson()
    {
        using var content = new TemporaryContentDirectory();
        content.WriteManifest();
        content.Write("network.json", """{"servers":[],"connections":[]}""");
        var store = new ContentEditorStore(content.Root);
        var baseline = store.Load().Files.Single(file => file.Key == "network");
        var definition = new
        {
            servers = new[] { new { hostname = "edge-kiosk", isHomeServer = false } },
            connections = Array.Empty<object>()
        };

        store.PublishFile("network", definition, baseline.SourceContentHash!);

        var json = File.ReadAllText(Path.Combine(content.Root, "network.json"));
        using var document = JsonDocument.Parse(json);
        Assert.Equal("edge-kiosk", document.RootElement.GetProperty("servers")[0].GetProperty("hostname").GetString());
        Assert.Contains(Environment.NewLine + "  \"servers\"", json);
        Assert.Empty(Directory.GetFiles(content.Root, "*.tmp", SearchOption.AllDirectories));
    }


    [Fact]
    public void PublishFile_ShippedNetwork_RoundTripsSemanticallyAndIsByteStable()
    {
        var shippedContentRoot = FindShippedContentRoot();
        using var content = new TemporaryContentDirectory();
        CopyShippedContentPackage(shippedContentRoot, content.Root);

        var store = new ContentEditorStore(content.Root);
        var original = store.Load();
        Assert.False(original.HasErrors);

        var originalNetwork = original.Files.Single(file => file.Key == "network");
        Assert.NotNull(originalNetwork.Definition);
        Assert.NotNull(originalNetwork.SourceContentHash);

        store.PublishFile("network", originalNetwork.Definition!, originalNetwork.SourceContentHash!);

        var afterFirstPublish = store.Load();
        var roundTrippedNetwork = afterFirstPublish.Files.Single(file => file.Key == "network");
        Assert.NotNull(roundTrippedNetwork.Definition);
        Assert.True(
            JsonElement.DeepEquals(
                JsonSerializer.SerializeToElement(originalNetwork.Definition),
                JsonSerializer.SerializeToElement(roundTrippedNetwork.Definition)));

        var firstPublishedBytes = File.ReadAllBytes(Path.Combine(content.Root, "network.json"));
        store.PublishFile("network", roundTrippedNetwork.Definition!, roundTrippedNetwork.SourceContentHash!);
        var secondPublishedBytes = File.ReadAllBytes(Path.Combine(content.Root, "network.json"));

        Assert.Equal(firstPublishedBytes, secondPublishedBytes);
    }

    private static string FindShippedContentRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
        {
            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                var manifestPath = Path.Combine(directory.FullName, "Content", "manifest.json");
                if (File.Exists(manifestPath))
                    return Path.GetDirectoryName(manifestPath)!;
                directory = directory.Parent;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the repository's shipped Content/manifest.json.");
    }

    private static void CopyShippedContentPackage(string sourceRoot, string destinationRoot)
    {
        var relativePaths = new[]
        {
            "manifest.json",
            "network.json",
            "progression.json",
            "narrative/events.json",
            "narrative/discoveries.json",
            "narrative/dialogue.json",
            "narrative/images.json"
        };

        foreach (var relativePath in relativePaths)
        {
            var sourcePath = Path.Combine(sourceRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            var destinationPath = Path.Combine(destinationRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            File.Copy(sourcePath, destinationPath);
        }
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
