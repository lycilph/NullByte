using System.Text.Json;
using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class GameContentLoaderTests
{
    [Fact]
    public async Task LoadAsync_WhenContentSetIsValid_ReturnsDefinitionsAndIdentity()
    {
        using var directory = new TemporaryDirectory();
        await WriteValidContentAsync(directory.Path);

        var content = await new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("nullbyte.default", content.ContentId);
        Assert.Equal("1.0.0", content.ContentVersion);
        Assert.Equal("home", Assert.Single(content.Network.Servers).Hostname);
        Assert.Equal("capability.files", Assert.Single(content.Progression.Capabilities!)?.Id);
    }

    [Fact]
    public async Task LoadAsync_WhenManifestIsMissing_ReportsMissingManifest()
    {
        using var directory = new TemporaryDirectory();

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("content.manifest.missing", diagnostic.Code);
        Assert.Equal("manifest.json", diagnostic.File);
    }

    [Fact]
    public async Task LoadAsync_WhenFormatVersionIsMissing_ReportsRequiredVersion()
    {
        using var directory = new TemporaryDirectory();
        await WriteManifestAsync(directory.Path, formatVersion: null);

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        var diagnostic = Assert.Single(exception.Diagnostics);
        Assert.Equal("content.version.required", diagnostic.Code);
        Assert.Equal("formatVersion", diagnostic.Path);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public async Task LoadAsync_WhenManifestUsesUnsupportedLegacyVersion_ReportsLegacyVersion(int version)
    {
        using var directory = new TemporaryDirectory();
        await WriteManifestAsync(directory.Path, formatVersion: version);

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic => diagnostic.Code == "content.version.legacyUnsupported");
    }

    [Fact]
    public async Task LoadAsync_WhenManifestUsesUnsupportedFutureVersion_ReportsFutureVersion()
    {
        using var directory = new TemporaryDirectory();
        await WriteManifestAsync(directory.Path, formatVersion: 2);

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic => diagnostic.Code == "content.version.futureUnsupported");
    }

    [Theory]
    [InlineData(null, "1.0.0", "contentId")]
    [InlineData("", "1.0.0", "contentId")]
    [InlineData("   ", "1.0.0", "contentId")]
    [InlineData("nullbyte.default", null, "contentVersion")]
    [InlineData("nullbyte.default", "", "contentVersion")]
    [InlineData("nullbyte.default", "   ", "contentVersion")]
    public async Task LoadAsync_WhenContentIdentityIsMissingOrEmpty_ReportsRequiredMetadata(
        string? contentId,
        string? contentVersion,
        string expectedPath)
    {
        using var directory = new TemporaryDirectory();
        await WriteManifestAsync(directory.Path, contentId: contentId, contentVersion: contentVersion);

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.Code == (expectedPath == "contentId"
                ? "content.manifest.identity.required"
                : "content.manifest.version.required") &&
            diagnostic.Path == expectedPath);
    }

    [Theory]
    [InlineData(" nullbyte.default", "1.0.0", "contentId")]
    [InlineData("nullbyte.default ", "1.0.0", "contentId")]
    [InlineData("nullbyte.default", " 1.0.0", "contentVersion")]
    [InlineData("nullbyte.default", "1.0.0 ", "contentVersion")]
    public async Task LoadAsync_WhenIdentityMetadataContainsSurroundingWhitespace_ReportsInvalidMetadata(
        string contentId,
        string contentVersion,
        string expectedPath)
    {
        using var directory = new TemporaryDirectory();
        await WriteManifestAsync(directory.Path, contentId: contentId, contentVersion: contentVersion);

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.Code == (expectedPath == "contentId"
                ? "content.manifest.identity.invalid"
                : "content.manifest.version.invalid") &&
            diagnostic.Path == expectedPath);
    }

    [Theory]
    [InlineData("../network.json")]
    [InlineData("..\\\\network.json")]
    [InlineData("/tmp/network.json")]
    [InlineData(@"C:\\outside\\network.json")]
    [InlineData(@"\\server\\share\\network.json")]
    public async Task LoadAsync_WhenManifestReferencesRootedOrTraversalPath_RejectsPath(string path)
    {
        using var directory = new TemporaryDirectory();
        await WriteManifestAsync(directory.Path, network: path);

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.Code == "content.manifest.path.invalid" && diagnostic.Path == "network");
    }

    [Fact]
    public async Task LoadAsync_WhenManifestReferencesPathOutsideRoot_RejectsPath()
    {
        using var directory = new TemporaryDirectory();
        await WriteManifestAsync(directory.Path, network: "../network.json");

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.Code == "content.manifest.path.invalid" && diagnostic.Path == "network");
    }

    [Fact]
    public async Task LoadAsync_WhenManifestReferencesSymbolicLink_RejectsPath()
    {
        using var directory = new TemporaryDirectory();
        using var outsideDirectory = new TemporaryDirectory();
        await WriteManifestAsync(directory.Path, network: "network-link.json");
        await File.WriteAllTextAsync(
            Path.Combine(outsideDirectory.Path, "network.json"),
            "{}",
            TestContext.Current.CancellationToken);
        try
        {
            File.CreateSymbolicLink(
                Path.Combine(directory.Path, "network-link.json"),
                Path.Combine(outsideDirectory.Path, "network.json"));
        }
        catch (IOException exception) when (
            OperatingSystem.IsWindows() &&
            (exception.HResult & 0xFFFF) == 1314)
        {
            throw Xunit.Sdk.SkipException.ForSkip(
                "Creating symbolic links requires the Windows symbolic-link privilege or Developer Mode.");
        }

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.Code == "content.manifest.path.reparsePoint" && diagnostic.Path == "network");
    }

    [Fact]
    public async Task LoadAsync_WhenRequiredFileIsMissing_ReportsSourceFile()
    {
        using var directory = new TemporaryDirectory();
        await WriteManifestAsync(directory.Path);

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.Code == "content.file.missing" && diagnostic.File == "network.json");
        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.Code == "content.file.missing" && diagnostic.File == "progression.json");
    }

    [Fact]
    public async Task LoadAsync_WhenDocumentsAreInvalid_AggregatesValidationDiagnosticsFromBothFiles()
    {
        using var directory = new TemporaryDirectory();
        await WriteManifestAsync(directory.Path);
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "network.json"),
            """{"servers":[{"hostname":"","maximumMoney":0,"startingMoney":0,"baseDifficulty":0,"minimumSecurity":1,"startingSecurity":1,"requiredHackingLevel":0,"growthParameter":0,"maximumRam":0,"ports":[],"requiredPorts":0}],"connections":[]}""",
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "progression.json"),
            """{"capabilities":[{"id":"","name":""}],"systems":[],"milestones":[],"programs":[]}""",
            TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic => diagnostic.File == "network.json");
        Assert.Contains(exception.Diagnostics, diagnostic => diagnostic.File == "progression.json");
    }

    [Fact]
    public async Task LoadAsync_WhenJsonIsMalformed_ReportsMalformedDocument()
    {
        using var directory = new TemporaryDirectory();
        await WriteManifestAsync(directory.Path);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "network.json"), "{", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "progression.json"), "{}", TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.Code == "content.document.invalid" && diagnostic.File == "network.json");
    }

    [Fact]
    public async Task LoadAsync_WhenCanceled_PropagatesCancellation()
    {
        using var directory = new TemporaryDirectory();
        await WriteValidContentAsync(directory.Path);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new GameContentLoader(directory.Path).LoadAsync(cancellation.Token));
    }

    [Fact]
    public async Task LoadAndValidateAsync_WhenContentIsValid_ExposesContentIdentity()
    {
        using var directory = new TemporaryDirectory();
        await WriteValidContentAsync(directory.Path);

        var result = await new GameContentLoader(directory.Path).LoadAndValidateAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("nullbyte.default", result.ContentId);
        Assert.Equal("1.0.0", result.ContentVersion);
        Assert.Empty(result.Diagnostics);
    }

    private static async Task WriteValidContentAsync(string directory)
    {
        await WriteManifestAsync(directory);
        await File.WriteAllTextAsync(
            Path.Combine(directory, "network.json"),
            """{"servers":[{"hostname":"home","maximumMoney":0,"startingMoney":0,"baseDifficulty":0,"minimumSecurity":1,"startingSecurity":1,"requiredHackingLevel":0,"growthParameter":0,"maximumRam":8,"hasRootAccess":true,"ports":[],"requiredPorts":0}],"connections":[]}""",
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            Path.Combine(directory, "progression.json"),
            """{"capabilities":[{"id":"capability.files","name":"File access","description":"Manage files"}],"systems":[],"milestones":[],"programs":[]}""",
            TestContext.Current.CancellationToken);
    }

    private static Task WriteManifestAsync(
        string directory,
        int? formatVersion = 1,
        string? contentId = "nullbyte.default",
        string? contentVersion = "1.0.0",
        string? network = "network.json",
        string? progression = "progression.json")
    {
        var manifest = new { formatVersion, contentId, contentVersion, network, progression };
        return File.WriteAllTextAsync(
            Path.Combine(directory, "manifest.json"),
            JsonSerializer.Serialize(manifest),
            TestContext.Current.CancellationToken);
    }
}
