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
        Assert.Equal(20, workspace.Documents.Count);
        Assert.False(workspace.HasUnsavedChanges);

        var expectedSections = new[]
        {
            "narrative.entries", "narrative.discoveries", "narrative.dialogues",
            "narrative.unlocks", "narrative.journalGuideEntries",
            "activities.facilities", "activities.courses", "activities.companies", "activities.crimes",
            "factions", "augmentations", "hardware", "balance",
            "network.setup", "network.servers", "network.connections", "network.files",
            "programs", "eventRules"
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
        content.DeleteFile("narrative-entries.json");

        var workspace = ContentPackWorkspace.Load(content.Path);

        Assert.Null(workspace.ValidatedSetup);
        var diagnostic = Assert.Single(workspace.Diagnostics);
        Assert.Equal(ContentDiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("content.missing-file", diagnostic.Code);
        Assert.Equal("narrative-entries.json", diagnostic.SourceFile);
        Assert.Equal("/narrative/entries", diagnostic.JsonPath);
    }

    [Fact]
    public void Load_MalformedSection_ReportsParseDiagnosticWithLocation()
    {
        using var content = new TemporaryContent();
        content.WriteFile("narrative-entries.json", "{\n  \"entries\": [\n}");

        var workspace = ContentPackWorkspace.Load(content.Path);

        Assert.Null(workspace.ValidatedSetup);
        var diagnostic = Assert.Single(workspace.Diagnostics);
        Assert.Equal("content.parse", diagnostic.Code);
        Assert.Equal("narrative-entries.json", diagnostic.SourceFile);
        Assert.Equal(3, diagnostic.Line);
        Assert.NotNull(diagnostic.Column);
        Assert.NotNull(diagnostic.JsonPath);
    }

    [Fact]
    public void Load_ManifestPathEscapingContentRoot_ReportsDiagnosticWithoutReadingOutside()
    {
        using var content = new TemporaryContent();
        content.EditJson("manifest.json", manifest => manifest["narrative"]!.AsObject()["entries"] = "../outside.json");

        var workspace = ContentPackWorkspace.Load(content.Path);

        Assert.Null(workspace.ValidatedSetup);
        var diagnostic = Assert.Single(workspace.Diagnostics);
        Assert.Equal("content.manifest-path", diagnostic.Code);
        Assert.Equal("manifest.json", diagnostic.SourceFile);
        Assert.Equal("/narrative/entries", diagnostic.JsonPath);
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
        Assert.Equal("content.balance.range", diagnostic.Code);
        Assert.Contains("HackChanceSkillFactor", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal("balance.json", diagnostic.SourceFile);
        Assert.Equal("/hackChanceSkillFactor", diagnostic.JsonPath);
        Assert.Equal("balance.balance", diagnostic.ContentTypeId);
        Assert.NotNull(diagnostic.Line);
        Assert.Null(workspace.ValidatedSetup);

        root.Set("hackChanceSkillFactor", original!);
        Assert.Empty(workspace.Validate());
        Assert.NotNull(workspace.ValidatedSetup);
    }

    [Fact]
    public void Validate_MultipleCrossContentErrors_ReportsAllDiagnosticsWithStructuredContext()
    {
        using var content = new TemporaryContent();
        var workspace = ContentPackWorkspace.Load(content.Path);

        var discoveriesDocument = Assert.IsType<ContentJsonObject>(
            workspace.FindDocumentBySection("narrative.discoveries")!.Root);
        var discoveries = Assert.IsType<ContentJsonArray>(discoveriesDocument.Get("discoveries"));
        var discovery = Assert.IsType<ContentJsonObject>(discoveries.Items[0].Value);
        discovery.Set("hostname", ContentJsonScalar.FromString("missing-server"));

        var programs = Assert.IsType<ContentJsonObject>(
            workspace.FindDocumentBySection("programs")!.Root);
        var programArray = Assert.IsType<ContentJsonArray>(programs.Get("programs"));
        var networkMap = programArray.Items
            .Select(item => Assert.IsType<ContentJsonObject>(item.Value))
            .Single(program => program.Get("id") is ContentJsonScalar { StringValue: "network-map" });
        var programEffects = Assert.IsType<ContentJsonArray>(networkMap.Get("effects"));
        var programEffect = Assert.IsType<ContentJsonObject>(programEffects.Items[0].Value);
        programEffect.Set("unlockId", ContentJsonScalar.FromString("missing.program.unlock"));

        var eventRules = Assert.IsType<ContentJsonObject>(
            workspace.FindDocumentBySection("eventRules")!.Root);
        var rules = Assert.IsType<ContentJsonArray>(eventRules.Get("rules"));
        var firstRule = Assert.IsType<ContentJsonObject>(rules.Items[0].Value);
        var ruleEffects = Assert.IsType<ContentJsonArray>(firstRule.Get("effects"));
        var ruleEffect = Assert.IsType<ContentJsonObject>(ruleEffects.Items[0].Value);
        ruleEffect.Set("unlockId", ContentJsonScalar.FromString("missing.rule.unlock"));

        var diagnostics = workspace.Validate();

        Assert.Null(workspace.ValidatedSetup);
        Assert.Equal(3, diagnostics.Count(diagnostic => diagnostic.Severity == ContentDiagnosticSeverity.Error));
        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == "content.reference.missing" &&
            diagnostic.ContentTypeId == "narrative.discoveries" &&
            diagnostic.SourceFile == "narrative-discoveries.json" &&
            diagnostic.JsonPath == "/discoveries/0/hostname" &&
            diagnostic.Line is not null &&
            diagnostic.Column is not null);
        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == "content.reference.missing" &&
            diagnostic.ContentTypeId == "programs.programs" &&
            diagnostic.DefinitionId == "network-map" &&
            diagnostic.SourceFile == "programs.json" &&
            diagnostic.JsonPath == "/programs/0/effects/0/unlockId");
        Assert.Contains(diagnostics, diagnostic =>
            diagnostic.Code == "content.reference.missing" &&
            diagnostic.ContentTypeId == "eventRules.rules" &&
            diagnostic.DefinitionId == "tutorial.status.used" &&
            diagnostic.SourceFile == "event-rules.json" &&
            diagnostic.JsonPath == "/rules/0/effects/0/unlockId");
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
