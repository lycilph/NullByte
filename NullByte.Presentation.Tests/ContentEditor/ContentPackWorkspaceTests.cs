using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ContentPackWorkspaceTests
{
    [Fact]
    public void Load_CheckedInPack_LoadsDocumentsAndValidatesThroughCoreBoundary()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);

        Assert.Empty(workspace.Diagnostics);
        Assert.NotNull(workspace.ValidatedSetup);
        Assert.NotNull(workspace.Manifest);
        Assert.Equal(10, workspace.Documents.Count);
        Assert.False(workspace.HasUnsavedChanges);

        var expectedSections = new[]
        {
            "narrative", "activities", "factions", "augmentations",
            "hardware", "balance", "network", "programs", "eventRules"
        };
        foreach (var section in expectedSections)
            Assert.NotNull(workspace.FindDocumentBySection(section));

        var balance = workspace.FindDocumentBySection("balance")!;
        Assert.Contains("// Hacking chance", balance.Serialize(), StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ManifestSectionInSubdirectory_ResolvesThroughManifest()
    {
        using var content = new TemporaryContent();
        content.WriteFile("nested/balance.json", File.ReadAllText(content.FilePath("balance.json")));
        content.EditJson("manifest.json", manifest => manifest["balance"] = "nested/balance.json");

        var workspace = ContentPackWorkspace.Load(content.Path);

        Assert.Empty(workspace.Diagnostics);
        Assert.NotNull(workspace.ValidatedSetup);
        var balance = workspace.FindDocumentBySection("balance");
        Assert.NotNull(balance);
        Assert.Equal("nested/balance.json", balance.RelativePath);
    }

    [Fact]
    public void Load_MissingReferencedFile_ReportsStructuredDiagnostic()
    {
        using var content = new TemporaryContent();
        content.DeleteFile("narrative.json");

        var workspace = ContentPackWorkspace.Load(content.Path);

        Assert.Null(workspace.ValidatedSetup);
        var diagnostic = Assert.Single(workspace.Diagnostics);
        Assert.Equal(ContentDiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("content.missing-file", diagnostic.Code);
        Assert.Equal("narrative.json", diagnostic.SourceFile);
        Assert.Equal("/narrative", diagnostic.JsonPath);
    }

    [Fact]
    public void Load_MalformedSection_ReportsParseDiagnosticWithLocation()
    {
        using var content = new TemporaryContent();
        content.WriteFile("narrative.json", "{\n  \"entries\": [\n}");

        var workspace = ContentPackWorkspace.Load(content.Path);

        Assert.Null(workspace.ValidatedSetup);
        var diagnostic = Assert.Single(workspace.Diagnostics);
        Assert.Equal("content.parse", diagnostic.Code);
        Assert.Equal("narrative.json", diagnostic.SourceFile);
        Assert.Equal(3, diagnostic.Line);
        Assert.NotNull(diagnostic.Column);
        Assert.NotNull(diagnostic.JsonPath);
    }

    [Fact]
    public void Load_ManifestPathEscapingContentRoot_ReportsDiagnosticWithoutReadingOutside()
    {
        using var content = new TemporaryContent();
        content.EditJson("manifest.json", manifest => manifest["narrative"] = "../outside.json");

        var workspace = ContentPackWorkspace.Load(content.Path);

        Assert.Null(workspace.ValidatedSetup);
        var diagnostic = Assert.Single(workspace.Diagnostics);
        Assert.Equal("content.manifest-path", diagnostic.Code);
        Assert.Equal("manifest.json", diagnostic.SourceFile);
        Assert.Equal("/narrative", diagnostic.JsonPath);
        Assert.Contains("escapes", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_AfterEdit_ReportsCoreValidationErrorsAndClearsWhenFixed()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        Assert.Empty(workspace.Diagnostics);

        var balance = workspace.FindDocumentBySection("balance")!;
        var root = Assert.IsType<ContentJsonObject>(balance.Root);
        var original = root.Get("hackChanceSkillFactor");
        root.Set("hackChanceSkillFactor", ContentJsonScalar.FromNumber(-1));

        var diagnostics = workspace.Validate();
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(ContentDiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("content.validation", diagnostic.Code);
        Assert.Contains("HackChanceSkillFactor", diagnostic.Message, StringComparison.Ordinal);
        Assert.Null(workspace.ValidatedSetup);

        root.Set("hackChanceSkillFactor", original!);
        Assert.Empty(workspace.Validate());
        Assert.NotNull(workspace.ValidatedSetup);
    }

    [Fact]
    public void UnsavedChanges_TracksDocumentsAndMarkAllSavedClears()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);
        var balance = workspace.FindDocumentBySection("balance")!;
        var root = Assert.IsType<ContentJsonObject>(balance.Root);

        root.Set("hackBalanceFactor", ContentJsonScalar.FromNumber(241));

        Assert.True(workspace.HasUnsavedChanges);
        Assert.Equal(1, workspace.DirtyDocumentCount);
        Assert.Equal(["balance.json"], workspace.DirtyDocumentPaths);

        workspace.MarkAllSaved();

        Assert.False(workspace.HasUnsavedChanges);
        Assert.Empty(workspace.DirtyDocumentPaths);
    }
}
