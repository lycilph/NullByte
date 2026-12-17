using NullByte.Core.Scripting;
using NullByte.Scripting.LanguageService;

namespace NullByte.Scripting.Tests.LanguageService;

public sealed partial class ScriptLanguageServiceTests : IDisposable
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

    [Fact]
    public async Task GetDiagnosticsAsync_WhenSourceHasCompilerError_ReturnsMappedSourceRange()
    {
        const string source = "var value = missing;";
        var request = new ScriptLanguageRequest(
            "diagnostics-compiler-error", "scripts/main.cx", source, 0, 7, []);

        var result = await service.GetDiagnosticsAsync(request, TestContext.Current.CancellationToken);

        var diagnostic = Assert.Single(result, item => item.Id == "CS0103");
        Assert.Equal("scripts/main.cx", diagnostic.File);
        Assert.Equal(1, diagnostic.Line);
        Assert.True(diagnostic.Column > 0);
        Assert.True(diagnostic.EndColumn > diagnostic.Column);
        Assert.Equal(ScriptDiagnosticSeverity.Error, diagnostic.Severity);
    }

    [Fact]
    public async Task GetDiagnosticsAsync_WhenScriptContainsUnsafeLoop_ReturnsScriptAnalyzerDiagnostic()
    {
        const string source = "while (true) { }";
        var request = new ScriptLanguageRequest(
            "diagnostics-security", "scripts/main.cx", source, 0, 8, []);

        var result = await service.GetDiagnosticsAsync(request, TestContext.Current.CancellationToken);

        Assert.Contains(result, diagnostic => diagnostic.Id == "NB1009"
            && diagnostic.File == "scripts/main.cx"
            && diagnostic.Severity == ScriptDiagnosticSeverity.Error);
    }

    [Fact]
    public async Task GetDiagnosticsAsync_WhenIncludeIsMissing_ReturnsIncludeDiagnostic()
    {
        const string source = "#include \"missing.cs\"\nvar value = 1;";
        var request = new ScriptLanguageRequest(
            "diagnostics-include", "scripts/main.cx", source, 0, 9, []);

        var result = await service.GetDiagnosticsAsync(request, TestContext.Current.CancellationToken);

        Assert.Contains(result, diagnostic => diagnostic.Id == "NB1001"
            && diagnostic.File == "scripts/main.cx"
            && diagnostic.Line == 1);
    }

    public void Dispose() => service.Dispose();


    [Fact]
    public async Task GetHoverAsync_OnScriptApiMember_ReturnsQuickInfo()
    {
        const string source = "nb.Player.GetSkillsAsync";
        var request = new ScriptLanguageRequest("hover", "main.cs", source, source.Length - 2, 1, []);

        var result = await service.GetHoverAsync(request, TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Contains("GetSkillsAsync", result.Signature, StringComparison.Ordinal);
        Assert.Contains("Gets every skill", result.Documentation, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetSignatureHelpAsync_InsideApiCall_ReturnsParameters()
    {
        const string source = "nb.Server.HackAsync(";
        var request = new ScriptLanguageRequest("signature", "main.cs", source, source.Length, 1, []);

        var result = await service.GetSignatureHelpAsync(request, TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.NotEmpty(result.Signatures);
        Assert.All(result.Signatures, signature => Assert.NotEmpty(signature.Label));
    }

    [Fact]
    public async Task GetDefinitionAsync_ForIncludedType_ReturnsIncludedFileLocation()
    {
        const string source = "#include \"helpers.cs\"\nvar helper = new Helper();";
        var request = new ScriptLanguageRequest(
            "definition", "main.cs", source, source.IndexOf("Helper", StringComparison.Ordinal), 1,
            [new ScriptSourceFile("helpers.cs", "public class Helper { }")]);

        var result = await service.GetDefinitionAsync(request, TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal("helpers.cs", result.File);
        Assert.Equal(1, result.Line);
    }
}
