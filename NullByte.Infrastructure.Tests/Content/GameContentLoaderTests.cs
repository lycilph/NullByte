using System.Text;
using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Content;

public sealed class GameContentLoaderTests
{
    [Fact]
    public async Task LoadAsync_WhenContentSetIsValid_ReturnsNetworkAndProgressionDefinitions()
    {
        using var directory = new TemporaryDirectory();
        await WriteValidContentAsync(directory.Path);

        var content = await new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal("home", Assert.Single(content.Network.Servers).Hostname);
        Assert.Equal("capability.files", Assert.Single(content.Progression.Capabilities!).Id);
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

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task LoadAsync_WhenManifestVersionIsUnsupported_ReportsVersion(int version)
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "manifest.json"),
            $$"""{"formatVersion":{{version}},"network":"network.json","progression":"progression.json"}""",
            TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic => diagnostic.Code == "content.version.unsupported");
    }

    [Fact]
    public async Task LoadAsync_WhenManifestReferencesPathOutsideRoot_RejectsPath()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "manifest.json"),
            """{"formatVersion":1,"network":"../network.json","progression":"progression.json"}""",
            TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<ContentLoadException>(
            () => new GameContentLoader(directory.Path).LoadAsync(TestContext.Current.CancellationToken));

        Assert.Contains(exception.Diagnostics, diagnostic =>
            diagnostic.Code == "content.manifest.path.invalid" && diagnostic.Path == "network");
    }

    [Fact]
    public async Task LoadAsync_WhenRequiredFileIsMissing_ReportsSourceFile()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "manifest.json"),
            """{"formatVersion":1,"network":"network.json","progression":"progression.json"}""",
            TestContext.Current.CancellationToken);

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
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "manifest.json"),
            """{"formatVersion":1,"network":"network.json","progression":"progression.json"}""",
            TestContext.Current.CancellationToken);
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
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "manifest.json"),
            """{"formatVersion":1,"network":"network.json","progression":"progression.json"}""",
            TestContext.Current.CancellationToken);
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

    private static async Task WriteValidContentAsync(string directory)
    {
        await File.WriteAllTextAsync(
            Path.Combine(directory, "manifest.json"),
            """{"formatVersion":1,"network":"network.json","progression":"progression.json"}""",
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            Path.Combine(directory, "network.json"),
            """{"servers":[{"hostname":"home","maximumMoney":0,"startingMoney":0,"baseDifficulty":0,"minimumSecurity":1,"startingSecurity":1,"requiredHackingLevel":0,"growthParameter":0,"maximumRam":8,"hasRootAccess":true,"ports":[],"requiredPorts":0}],"connections":[]}""",
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            Path.Combine(directory, "progression.json"),
            """{"capabilities":[{"id":"capability.files","name":"File access","description":"Manage files"}],"systems":[],"milestones":[],"programs":[]}""",
            TestContext.Current.CancellationToken);
    }
}
