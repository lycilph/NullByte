using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class ContentManifestIdentityProviderTests
{
    [Fact]
    public async Task Load_ValidManifest_ReturnsDeclaredIdentity()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(path, """
            { "formatVersion": 1, "contentId": "nullbyte.default", "contentVersion": "2.1.0" }
            """, TestContext.Current.CancellationToken);

        var identity = new ContentManifestIdentityProvider(path).Load();

        Assert.Equal("nullbyte.default", identity.Id);
        Assert.Equal("2.1.0", identity.Version);
    }

    [Fact]
    public async Task Load_AfterSuccessfulRead_ReturnsCachedIdentity()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetFilePath("manifest.json");
        await File.WriteAllTextAsync(path, """
            { "contentId": "nullbyte.default", "contentVersion": "1.0.0" }
            """, TestContext.Current.CancellationToken);
        var provider = new ContentManifestIdentityProvider(path);

        var first = provider.Load();
        await File.WriteAllTextAsync(path, """
            { "contentId": "nullbyte.default", "contentVersion": "9.9.9" }
            """, TestContext.Current.CancellationToken);

        Assert.Same(first, provider.Load());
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

        Assert.Throws<InvalidDataException>(() => new ContentManifestIdentityProvider(path).Load());
    }

    [Fact]
    public void Load_MissingManifest_ThrowsFileNotFoundException()
    {
        using var directory = new TemporaryDirectory();

        Assert.Throws<FileNotFoundException>(
            () => new ContentManifestIdentityProvider(directory.GetFilePath("manifest.json")).Load());
    }
}
