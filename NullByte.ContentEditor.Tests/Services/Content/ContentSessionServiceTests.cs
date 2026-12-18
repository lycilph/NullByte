using System.IO;
using NullByte.ContentEditor.Services.Content;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Tests.Services.Content;

public sealed class ContentSessionServiceTests
{
    [Fact]
    public void OpenPackage_ValidPackage_ReplacesSessionAndPersistsRoot()
    {
        using var packages = new TemporaryPackages();
        var initialRoot = packages.Create("initial", "nullbyte.initial");
        var selectedRoot = packages.Create("selected", "nullbyte.selected");
        var settingsPath = Path.Combine(packages.Root, "settings.json");
        var resolver = new ContentEditorRootResolver(settingsPath);
        var session = new ContentSessionService(initialRoot, resolver);
        var changed = false;
        session.SessionChanged += (_, _) => changed = true;

        session.OpenPackage(Path.Combine(selectedRoot, "manifest.json"));

        Assert.Equal(selectedRoot, session.LoadResult.Root.Path);
        Assert.Equal("nullbyte.selected", session.LoadResult.Root.ContentId);
        Assert.False(session.HasChanges);
        Assert.True(changed);
        Assert.Equal(selectedRoot, resolver.Resolve([], packages.CreateDirectory("executable"), packages.CreateDirectory("working")));
    }

    [Fact]
    public void OpenPackage_InvalidPackage_PreservesCurrentSessionAndDrafts()
    {
        using var packages = new TemporaryPackages();
        var initialRoot = packages.Create("initial", "nullbyte.initial");
        var invalidRoot = packages.Create("invalid", "nullbyte.invalid", malformedNetwork: true);
        var resolver = new ContentEditorRootResolver(Path.Combine(packages.Root, "settings.json"));
        var session = new ContentSessionService(initialRoot, resolver);
        var originalLoad = session.LoadResult;
        var originalWorkingCopy = session.WorkingCopy;
        session.WorkingCopy.GetFile("network").MarkItemDirty("draft-server");

        Assert.Throws<InvalidDataException>(() =>
            session.OpenPackage(Path.Combine(invalidRoot, "manifest.json")));

        Assert.Same(originalLoad, session.LoadResult);
        Assert.Same(originalWorkingCopy, session.WorkingCopy);
        Assert.True(session.HasChanges);
        Assert.Null(resolver.Resolve([], packages.CreateDirectory("executable"), packages.CreateDirectory("working")));
    }

    private sealed class TemporaryPackages : IDisposable
    {
        public TemporaryPackages()
        {
            Root = Path.Combine(Path.GetTempPath(), "NullByte.ContentEditor.SessionTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public string CreateDirectory(string name)
        {
            var path = Path.Combine(Root, name);
            Directory.CreateDirectory(path);
            return path;
        }

        public string Create(string name, string contentId, bool malformedNetwork = false)
        {
            var root = CreateDirectory(name);
            Write(root, "manifest.json", $$"""
            {
              "formatVersion": 1,
              "contentId": "{{contentId}}",
              "contentVersion": "1.0.0",
              "network": "network.json",
              "progression": "progression.json",
              "narrativeEvents": "narrative/events.json",
              "discoveries": "narrative/discoveries.json",
              "dialogue": "narrative/dialogue.json",
              "images": "narrative/images.json"
            }
            """);
            Write(root, "network.json", malformedNetwork ? "{ invalid" : """{"servers":[],"connections":[]}""");
            Write(root, "progression.json", """{"capabilities":[],"systems":[],"milestones":[],"programs":[]}""");
            Write(root, "narrative/events.json", """{"events":[]}""");
            Write(root, "narrative/discoveries.json", """{"discoveries":[]}""");
            Write(root, "narrative/dialogue.json", """{"entries":[]}""");
            Write(root, "narrative/images.json", """{"images":[]}""");
            return root;
        }

        private static void Write(string root, string relativePath, string value)
        {
            var path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, value);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
