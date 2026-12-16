using NullByte.Core.Scripting;
using NullByte.Scripting.LanguageService;

namespace NullByte.Scripting.Tests.LanguageService;

public sealed class ScriptLanguageServiceTests : IDisposable
{
    private readonly ScriptLanguageService service = new();

    [Fact]
    public async Task GetCompletionsAsync_AfterScriptApiMemberAccess_ReturnsApiProperties()
    {
        const string source = "nb.";
        var request = new ScriptLanguageRequest(
            "document-1",
            "main.cs",
            source,
            source.Length,
            12,
            [])
        {
            TriggerKind = ScriptCompletionTriggerKind.Insertion,
            TriggerCharacter = '.',
        };

        var result = await service.GetCompletionsAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal("document-1", result.DocumentId);
        Assert.Equal(12, result.DocumentVersion);
        Assert.Equal(source.Length, result.CaretOffset);
        Assert.Contains(result.Items, item => item.DisplayText == "Player");
        Assert.Contains(result.Items, item => item.DisplayText == "Files");
        Assert.All(result.Items, item =>
        {
            Assert.NotEmpty(item.Changes);
            Assert.All(item.Changes, change =>
            {
                Assert.InRange(change.Start, 0, source.Length);
                Assert.InRange(change.Length, 0, source.Length - change.Start);
            });
        });
    }

    [Fact]
    public async Task GetCompletionsAsync_WithIncludedType_OffersItsMembers()
    {
        const string source = "#include \"helpers.cs\"\nHelper.";
        var request = new ScriptLanguageRequest(
            "document-include",
            "main.cs",
            source,
            source.Length,
            3,
            [new ScriptSourceFile(
                "helpers.cs",
                "public static class Helper { public static string Name { get; } }")]);

        var result = await service.GetCompletionsAsync(request, TestContext.Current.CancellationToken);

        Assert.Contains(result.Items, item => item.DisplayText == "Name");
    }

    [Fact]
    public async Task GetCompletionsAsync_WithIncompleteExpression_ReturnsWithoutThrowing()
    {
        const string source = "var player = nb.Player.";
        var request = new ScriptLanguageRequest(
            "document-incomplete",
            "main.cs",
            source,
            source.Length,
            1,
            []);

        var result = await service.GetCompletionsAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal("document-incomplete", result.DocumentId);
    }

    [Fact]
    public async Task GetCompletionsAsync_WithCanceledToken_ThrowsOperationCanceledException()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var request = new ScriptLanguageRequest(
            "document-canceled",
            "main.cs",
            "nb.",
            3,
            1,
            []);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.GetCompletionsAsync(request, cancellation.Token));
    }

    public void Dispose() => service.Dispose();
}
