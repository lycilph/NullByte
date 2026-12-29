using NullByte.Scripting.Language;

namespace NullByte.Scripting.Tests;

public sealed class LanguageServiceTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetCompletionsAsync_MemberAccess_ReturnsMappedPrimaryEdits()
    {
        using var service = new ScriptLanguageService();
        var request = new ScriptLanguageRequest(
            "doc",
            "script.cs",
            "nb.P",
            4,
            7,
            [])
        {
            TriggerKind = ScriptCompletionTriggerKind.Insertion,
            TriggerCharacter = 'P'
        };

        var result = await service.GetCompletionsAsync(request, TestCancellation);

        Assert.Equal("doc", result.DocumentId);
        Assert.Equal(7, result.DocumentVersion);
        Assert.Equal(4, result.CaretOffset);
        Assert.NotEmpty(result.Items);
        Assert.Contains(result.Items, item => item.DisplayText.StartsWith("Print", StringComparison.Ordinal) ||
                                              item.DisplayText.StartsWith("Player", StringComparison.Ordinal));
        Assert.All(result.Items, item => Assert.All(item.Changes, change =>
        {
            Assert.InRange(change.Start, 0, request.SourceText.Length);
            Assert.InRange(change.Length, 0, request.SourceText.Length - change.Start);
        }));
    }

    [Fact]
    public async Task GetHoverAndSignatureHelp_ScriptApi_ReturnDocumentationAndActiveSignature()
    {
        using var service = new ScriptLanguageService();
        var hoverRequest = new ScriptLanguageRequest(
            "hover",
            "script.cs",
            "var player = nb.Player;",
            19,
            1,
            []);
        var signatureRequest = new ScriptLanguageRequest(
            "signature",
            "script.cs",
            "nb.Print(",
            9,
            2,
            []);

        var hover = await service.GetHoverAsync(hoverRequest, TestCancellation);
        var signature = await service.GetSignatureHelpAsync(signatureRequest, TestCancellation);

        Assert.NotNull(hover);
        Assert.False(string.IsNullOrWhiteSpace(hover.Signature));
        Assert.NotNull(signature);
        Assert.NotEmpty(signature.Signatures);
        Assert.InRange(signature.ActiveSignature, 0, signature.Signatures.Count - 1);
    }

    [Fact]
    public async Task GetDefinitionAsync_IncludedType_ReturnsIncludeFileAndMappedLine()
    {
        using var service = new ScriptLanguageService();
        const string source = """
            #include "lib/types.cs"
            var value = new SharedType();
            """;
        const string include = """
            public sealed class SharedType
            {
            }
            """;
        var caret = source.IndexOf("SharedType();", StringComparison.Ordinal);
        var request = new ScriptLanguageRequest(
            "definition",
            "script.cs",
            source,
            caret,
            3,
            [new ScriptSourceFile("lib/types.cs", include)]);

        var result = await service.GetDefinitionAsync(request, TestCancellation);

        Assert.NotNull(result);
        Assert.Equal("lib/types.cs", result.File);
        Assert.Equal(1, result.Line);
        Assert.True(result.Column > 0);
    }

    [Fact]
    public async Task GetIncludedSourcesAsync_NoDirectives_DoesNotReadFiles()
    {
        var readPaths = new List<string>();
        var provider = new ScriptIncludeSnapshotProvider();

        var result = await provider.GetIncludedSourcesAsync(
            "scripts/main.cs",
            "nb.Print(1);",
            [],
            (path, _) =>
            {
                readPaths.Add(path);
                return Task.FromResult<string?>(null);
            },
            TestCancellation);

        Assert.Empty(result);
        Assert.Empty(readPaths);
    }

    [Fact]
    public async Task GetIncludedSourcesAsync_RecursiveIncludes_ReadsOnlyReachableFilesAndPrefersOpenBuffers()
    {
        var files = new Dictionary<string, string>
        {
            ["lib/a.cs"] = "#include \"lib/b.cs\"\n",
            ["lib/b.cs"] = "disk b",
            ["lib/unused.cs"] = "unused",
        };
        var readPaths = new List<string>();
        var provider = new ScriptIncludeSnapshotProvider();

        var result = await provider.GetIncludedSourcesAsync(
            "scripts/main.cs",
            "#include \"lib/a.cs\"\nnb.Print(1);",
            [new ScriptSourceFile("lib/b.cs", "unsaved b")],
            (path, _) =>
            {
                readPaths.Add(path);
                return Task.FromResult<string?>(files.GetValueOrDefault(path));
            },
            TestCancellation);

        Assert.Equal(["lib/a.cs"], readPaths);
        Assert.Contains(result, file => file.Path == "lib/a.cs" && file.SourceText == files["lib/a.cs"]);
        Assert.Contains(result, file => file.Path == "lib/b.cs" && file.SourceText == "unsaved b");
        Assert.DoesNotContain(result, file => file.Path == "lib/unused.cs");
    }
}
