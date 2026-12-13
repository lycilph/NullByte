using NullByte.Core.GameRuntime;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.ViewModels.Editor;

namespace NullByte.Presentation.Tests;

public sealed class ExplorerViewModelTests
{
    [Fact]
    public async Task LoadRootAsync_LoadsConnectedServerRoot()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var viewModel = new ExplorerViewModel(session);

        await viewModel.LoadRootAsync();

        Assert.NotNull(viewModel.Root);
        var root = viewModel.Root;
        Assert.Equal("home", root.Name);
        Assert.Contains(root.Children, child => child.IsDirectory && child.Name == "scripts");
        Assert.Contains(root.Children, child => !child.IsDirectory && child.Name == "notes.txt");
        Assert.Equal(ExplorerNodeKind.Text, root.Children.Single(c => c.Name == "notes.txt").Kind);
        Assert.Equal([""], game.ListingQueries);
    }

    [Fact]
    public async Task ExpandDirectory_LoadsChildrenOnce()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var viewModel = new ExplorerViewModel(session);
        await viewModel.LoadRootAsync();
        var scripts = viewModel.Root!.Children.Single(c => c.Name == "scripts");

        scripts.IsExpanded = true;
        await scripts.EnsureChildrenLoadedAsync();
        await scripts.EnsureChildrenLoadedAsync();

        Assert.Contains(scripts.Children, child => child.Name == "init.cs" && child.Kind == ExplorerNodeKind.Script);
        Assert.Equal(1, game.ListingQueries.Count(path => path == "scripts"));
    }

    [Fact]
    public async Task RefreshAsync_PreservesExpansion()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var viewModel = new ExplorerViewModel(session);
        await viewModel.LoadRootAsync();
        var scripts = viewModel.Root!.Children.Single(c => c.Name == "scripts");
        scripts.IsExpanded = true;
        await scripts.EnsureChildrenLoadedAsync();

        await viewModel.RefreshAsync();

        var refreshed = viewModel.Root!.Children.Single(c => c.Name == "scripts");
        Assert.True(refreshed.IsExpanded);
        Assert.Contains(refreshed.Children, child => child.Name == "init.cs");
    }

    [Fact]
    public async Task SelectNode_WhenFileSelected_RaisesFileSelectedWithCanonicalPath()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var viewModel = new ExplorerViewModel(session);
        await viewModel.LoadRootAsync();
        var scripts = viewModel.Root!.Children.Single(c => c.Name == "scripts");
        scripts.IsExpanded = true;
        await scripts.EnsureChildrenLoadedAsync();
        var init = scripts.Children.Single(c => c.Name == "init.cs");

        string? selected = null;
        viewModel.FileSelected += path => selected = path;
        viewModel.SelectNode(init);
        viewModel.SelectNode(scripts);

        Assert.Equal("scripts/init.cs", selected);
        Assert.Equal("scripts", viewModel.SelectedNode!.Path);
    }

    [Fact]
    public async Task ExpandToPathAsync_ExpandsAncestors()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var viewModel = new ExplorerViewModel(session);
        await viewModel.LoadRootAsync();

        await viewModel.ExpandToPathAsync("config");

        var config = viewModel.Root!.Children.Single(c => c.Name == "config");
        Assert.True(config.IsExpanded);
        Assert.Contains(config.Children, child => child.Name == "settings.json");
    }
}
