using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests.ContentEditor;

public sealed class ContentEditorHostingTests
{
    [Fact]
    public void ContentTypeCatalog_DefaultRegistrations_ResolveCheckedInPackCounts()
    {
        var workspace = ContentPackWorkspace.Load(ContentLoader.DefaultDirectory);
        var viewModel = new ContentEditorWorkspaceViewModel(workspace, ContentTypeCatalog.CreateDefault());

        Assert.Equal(16, viewModel.ContentTypes.Count);
        var counts = viewModel.ContentTypes.ToDictionary(item => item.Registration.Identifier, item => item.DefinitionCount);
        Assert.Equal(16, counts["narrative.entries"]);
        Assert.Equal(8, counts["activities.courses"]);
        Assert.Equal(50, counts["network.servers"]);
        Assert.Equal(31, counts["eventRules.rules"]);
        Assert.Equal(1, counts["balance.balance"]);
    }

    [Fact]
    public void ContentEditorHostViewModel_OpenAndClose_LoadsLazilyAndKeepsDocuments()
    {
        var host = new ContentEditorHostViewModel(ContentLoader.DefaultDirectory);

        Assert.False(host.IsOpen);
        Assert.Null(host.Editor);

        host.OpenCommand.Execute(null);

        Assert.True(host.IsOpen);
        Assert.Null(host.LoadError);
        var editor = Assert.IsType<ContentEditorWorkspaceViewModel>(host.Editor);
        Assert.Empty(editor.Diagnostics);

        host.CloseCommand.Execute(null);
        Assert.False(host.IsOpen);

        host.OpenCommand.Execute(null);
        Assert.True(host.IsOpen);
        Assert.Same(editor, host.Editor);
    }

    [Fact]
    public void ContentEditorHostViewModel_MissingContentRoot_OpensWithDiagnostics()
    {
        using var directory = new TemporaryDirectory();
        var missing = Path.Combine(directory.Path, "missing-content");
        var host = new ContentEditorHostViewModel(missing);

        host.OpenCommand.Execute(null);

        Assert.True(host.IsOpen);
        var editor = Assert.IsType<ContentEditorWorkspaceViewModel>(host.Editor);
        Assert.Contains(editor.Diagnostics, diagnostic => diagnostic.Code == "content.directory-missing");
    }

    [Fact]
    public void ContentEditorContentRoot_ResolvesRepositoryAuthoringRootOrFallback()
    {
        using var directory = new TemporaryDirectory();
        var repo = Path.Combine(directory.Path, "repo");
        var content = Path.Combine(repo, "Content");
        Directory.CreateDirectory(content);
        File.WriteAllText(Path.Combine(content, "manifest.json"), "{}");
        File.WriteAllText(Path.Combine(repo, "NullByte.slnx"), string.Empty);
        var fallback = Path.Combine(directory.Path, "fallback");

        var fromWorking = ContentEditorContentRoot.ResolveDefault(
            workingDirectory: repo,
            applicationDirectory: Path.Combine(repo, "bin"),
            fallbackDirectory: fallback);
        var fromApplication = ContentEditorContentRoot.ResolveDefault(
            workingDirectory: directory.Path,
            applicationDirectory: Path.Combine(repo, "NullByte.Presentation", "bin"),
            fallbackDirectory: fallback);
        var missing = ContentEditorContentRoot.ResolveDefault(
            workingDirectory: Path.Combine(directory.Path, "empty"),
            applicationDirectory: Path.Combine(directory.Path, "empty-bin"),
            fallbackDirectory: fallback);

        Assert.Equal(content, fromWorking);
        Assert.Equal(content, fromApplication);
        Assert.Equal(Path.GetFullPath(fallback), missing);
    }
}
