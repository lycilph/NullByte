using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor.Documents;
using System.IO;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ContentLoaderDocumentsTests
{
    [Fact]
    public void LoadDocuments_CheckedInContent_LoadsSamePack()
    {
        var files = ReadCheckedInDocuments();

        var setup = new ContentLoader().LoadDocuments(files);

        Assert.Equal(50, setup.Servers.Length);
        Assert.Equal(68, setup.Connections.Length);
        Assert.Equal(8, setup.Content.Courses.Length);
        Assert.Equal(240d, setup.Balance.HackBalanceFactor);
    }

    [Fact]
    public void LoadDocuments_MissingManifest_ThrowsContentLoadException()
    {
        var files = ReadCheckedInDocuments();
        files.Remove("manifest.json");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().LoadDocuments(files));

        Assert.Contains("manifest.json", exception.Message, StringComparison.Ordinal);
        Assert.Equal("manifest.json", exception.SourceFile);
    }

    [Fact]
    public void LoadDocuments_MissingSectionFile_ThrowsContentLoadException()
    {
        var files = ReadCheckedInDocuments();
        files.Remove("narrative-entries.json");

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().LoadDocuments(files));

        Assert.Contains("narrative-entries.json", exception.Message, StringComparison.Ordinal);
        Assert.Equal("narrative-entries.json", exception.SourceFile);
    }

    [Fact]
    public void LoadDocuments_ManifestPathEscapesRoot_ThrowsContentLoadException()
    {
        var files = ReadCheckedInDocuments();
        var manifest = ContentJsonDocument.Parse(files["manifest.json"]);
        var root = Assert.IsType<ContentJsonObject>(manifest.Root);
        var narrative = Assert.IsType<ContentJsonObject>(root.Get("narrative"));
        narrative.Set("entries", ContentJsonScalar.FromString("../outside.json"));
        files["manifest.json"] = manifest.Serialize();

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().LoadDocuments(files));

        Assert.Contains("path", exception.Message, StringComparison.Ordinal);
        Assert.Equal("manifest.json", exception.SourceFile);
    }

    [Fact]
    public void LoadDocuments_InvalidJson_ReportsSourceFile()
    {
        var files = ReadCheckedInDocuments();
        files["narrative-entries.json"] = "{ not json";

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().LoadDocuments(files));

        Assert.Contains("narrative-entries.json", exception.Message, StringComparison.Ordinal);
        Assert.Equal("narrative-entries.json", exception.SourceFile);
    }

    [Fact]
    public void LoadDocuments_EmptySectionFile_ReportsSourceFile()
    {
        var files = ReadCheckedInDocuments();
        files["narrative-entries.json"] = "   ";

        var exception = Assert.Throws<ContentLoadException>(() => new ContentLoader().LoadDocuments(files));

        Assert.Contains("narrative-entries.json", exception.Message, StringComparison.Ordinal);
        Assert.Equal("narrative-entries.json", exception.SourceFile);
    }

    private static Dictionary<string, string> ReadCheckedInDocuments()
    {
        var root = ContentLoader.DefaultDirectory;
        return Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories)
            .ToDictionary(
                file => Path.GetRelativePath(root, file).Replace('\\', '/'),
                File.ReadAllText,
                StringComparer.OrdinalIgnoreCase);
    }
}
