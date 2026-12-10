using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class ContentManifestProviderTests
{
    [Fact]
    public async Task Load_ValidManifest_ReturnsDeclaredIdentity()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(path, """
            { "formatVersion": 1, "contentId": "nullbyte.default", "contentVersion": "2.1.0" }
            """, TestContext.Current.CancellationToken);

        var identity = new ContentManifestProvider(path).Load();

        Assert.Equal("nullbyte.default", identity.Id);
        Assert.Equal("2.1.0", identity.Version);
    }

    [Fact]
    public async Task Load_AfterSuccessfulRead_ReturnsCachedIdentity()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(path, """
            { "contentId": "nullbyte.default", "contentVersion": "1.0.0", "custom": "first.json" }
            """, TestContext.Current.CancellationToken);
        var provider = new ContentManifestProvider(path);

        var first = provider.Load();
        var firstFile = provider.GetContentFilePath("custom");
        await File.WriteAllTextAsync(path, """
            { "contentId": "nullbyte.default", "contentVersion": "9.9.9", "custom": "second.json" }
            """, TestContext.Current.CancellationToken);

        Assert.Same(first, provider.Load());
        Assert.Equal(Path.GetFullPath(directory.GetFilePath("first.json")), firstFile);
        Assert.Equal(firstFile, provider.GetContentFilePath("custom"));
    }

    [Theory]
    [InlineData("{ \"contentVersion\": \"1.0.0\" }")]
    [InlineData("{ \"contentId\": \"nullbyte.default\" }")]
    [InlineData("{ \"contentId\": \" \", \"contentVersion\": \"1.0.0\" }")]
    [InlineData("{ \"contentId\": 7, \"contentVersion\": \"1.0.0\" }")]
    [InlineData("[]")]
    [InlineData("not json")]
    public async Task Load_InvalidManifest_ThrowsInvalidDataException(string json)
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(path, json, TestContext.Current.CancellationToken);

        Assert.Throws<InvalidDataException>(() => new ContentManifestProvider(path).Load());
    }

    [Fact]
    public async Task GetContentFilePath_ResolvesArbitraryManifestEntry()
    {
        using var directory = new TemporaryDirectory();
        var manifestPath = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(manifestPath, """
            { "contentId": "nullbyte.default", "contentVersion": "1.0.0", "custom": "nested/custom.json" }
            """, TestContext.Current.CancellationToken);

        var provider = new ContentManifestProvider(manifestPath);

        Assert.Equal(
            Path.GetFullPath(directory.GetFilePath("nested/custom.json")),
            provider.GetContentFilePath("custom"));
    }

    [Theory]
    [InlineData("../outside.json")]
    [InlineData("/outside.json")]
    public async Task GetContentFilePath_PathOutsideContentDirectory_ThrowsInvalidDataException(string filePath)
    {
        using var directory = new TemporaryDirectory();
        var manifestPath = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(manifestPath, $$"""
            { "contentId": "nullbyte.default", "contentVersion": "1.0.0", "custom": "{{filePath}}" }
            """, TestContext.Current.CancellationToken);

        var provider = new ContentManifestProvider(manifestPath);

        Assert.Throws<InvalidDataException>(() => provider.GetContentFilePath("custom"));
    }

    [Fact]
    public void Load_MissingManifest_ThrowsFileNotFoundException()
    {
        using var directory = new TemporaryDirectory();

        Assert.Throws<FileNotFoundException>(
            () => new ContentManifestProvider(directory.GetFilePath("manifest.json")).Load());
    }
}
