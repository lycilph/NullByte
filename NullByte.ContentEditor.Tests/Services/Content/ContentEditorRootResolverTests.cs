using System.IO;
using NullByte.Infrastructure.ContentEditing;

namespace NullByte.ContentEditor.Tests.Services.Content;

public sealed class ContentEditorRootResolverTests
{
    [Fact]
    public void Resolve_CommandLineArgument_TakesPrecedenceAndAcceptsProjectRoot()
    {
        using var directories = new TemporaryDirectories();
        var contentRoot = directories.CreateContentRoot("command-line");
        var resolver = new ContentEditorRootResolver(Path.Combine(directories.Root, "settings.json"));

        var resolved = resolver.Resolve(
            ["--content", Path.GetDirectoryName(contentRoot)!],
            directories.CreateDirectory("executable"),
            directories.CreateDirectory("working"));

        Assert.Equal(contentRoot, resolved);
    }

    [Fact]
    public void Resolve_SavedSetting_TakesPrecedenceOverAutomaticDiscovery()
    {
        using var directories = new TemporaryDirectories();
        var savedRoot = directories.CreateContentRoot("saved");
        var discoveredRoot = directories.CreateContentRoot("discovered");
        var settings = Path.Combine(directories.Root, "settings.json");
        var resolver = new ContentEditorRootResolver(settings);
        resolver.Save(savedRoot);

        var resolved = resolver.Resolve(
            [],
            directories.CreateDirectory("executable"),
            Path.GetDirectoryName(discoveredRoot)!);

        Assert.Equal(savedRoot, resolved);
    }

    [Fact]
    public void Resolve_WalksUpFromCurrentDirectoryForDefaultContent()
    {
        using var directories = new TemporaryDirectories();
        var contentRoot = directories.CreateContentRoot("repository", "nullbyte.default");
        var nestedWorkingDirectory = directories.CreateDirectory(Path.Combine("repository", "tools", "editor"));
        var resolver = new ContentEditorRootResolver(Path.Combine(directories.Root, "missing-settings.json"));

        var resolved = resolver.Resolve([], directories.CreateDirectory("external"), nestedWorkingDirectory);

        Assert.Equal(contentRoot, resolved);
    }

    [Fact]
    public void ValidateExplicitRoot_RejectsBuildOutputDirectory()
    {
        using var directories = new TemporaryDirectories();
        var contentRoot = directories.CreateContentRoot(Path.Combine("bin", "Debug", "Content"));

        var resolver = new ContentEditorRootResolver(Path.Combine(directories.Root, "settings.json"));

        Assert.Throws<InvalidOperationException>(() => resolver.ValidateExplicitRoot(contentRoot));
    }

    [Fact]
    public void ValidateManifestPath_ValidManifest_ReturnsContainingDirectory()
    {
        using var directories = new TemporaryDirectories();
        var contentRoot = directories.CreateContentRoot("selected-package");
        var resolver = new ContentEditorRootResolver(Path.Combine(directories.Root, "settings.json"));

        var resolved = resolver.ValidateManifestPath(Path.Combine(contentRoot, "manifest.json"));

        Assert.Equal(contentRoot, resolved);
    }

    [Fact]
    public void ValidateManifestPath_NonManifestFile_RejectsSelection()
    {
        using var directories = new TemporaryDirectories();
        var contentRoot = directories.CreateContentRoot("selected-package");
        var networkPath = Path.Combine(contentRoot, "network.json");
        File.WriteAllText(networkPath, "{}");
        var resolver = new ContentEditorRootResolver(Path.Combine(directories.Root, "settings.json"));

        Assert.Throws<ArgumentException>(() => resolver.ValidateManifestPath(networkPath));
    }

    [Fact]
    public void ValidateManifestPath_BuildOutputManifest_RejectsSelection()
    {
        using var directories = new TemporaryDirectories();
        var contentRoot = directories.CreateContentRoot(Path.Combine("bin", "Debug", "Content"));
        var resolver = new ContentEditorRootResolver(Path.Combine(directories.Root, "settings.json"));

        Assert.Throws<InvalidOperationException>(() =>
            resolver.ValidateManifestPath(Path.Combine(contentRoot, "manifest.json")));
    }

    private sealed class TemporaryDirectories : IDisposable
    {
        public TemporaryDirectories()
        {
            Root = Path.Combine(Path.GetTempPath(), "NullByte.ContentEditor.RootTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public string CreateDirectory(string relativePath)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(path);
            return path;
        }

        public string CreateContentRoot(string relativePath, string contentId = "nullbyte.default")
        {
            var contentRoot = CreateDirectory(Path.Combine(relativePath, "Content"));
            File.WriteAllText(Path.Combine(contentRoot, "manifest.json"),
                $$"""{"contentId":"{{contentId}}","contentVersion":"1.0.0"}""");
            return contentRoot;
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
