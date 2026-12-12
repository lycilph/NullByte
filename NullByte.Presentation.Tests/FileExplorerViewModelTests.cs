using NullByte.Core.GameRuntime.Queries;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class FileExplorerViewModelTests
{
    [Fact]
    public async Task RefreshAsync_PopulatesRootsWithDirectoriesFirst()
    {
        var explorer = CreateExplorer(serverName: "home");

        await explorer.RefreshAsync();

        Assert.Equal("home", explorer.ServerName);
        Assert.Equal(["scripts", "notes.txt"], explorer.Roots.Select(node => node.Name));
        Assert.True(explorer.Roots[0].IsDirectory);
        Assert.False(explorer.Roots[1].IsDirectory);
    }

    [Fact]
    public async Task ExpandFolder_LoadsChildrenLazily()
    {
        var listCalls = new List<string>();
        var explorer = CreateExplorer(serverName: "home", listCalls: listCalls);
        await explorer.RefreshAsync();
        var scripts = explorer.Roots.Single(node => node.Name == "scripts");

        Assert.Empty(scripts.Children);
        Assert.DoesNotContain("scripts", listCalls);

        scripts.IsExpanded = true;
        await WaitForConditionAsync(() => scripts.Children.Count == 2);

        Assert.Contains("scripts", listCalls);
        Assert.Equal(["farm.cs", "tool.cs"], scripts.Children.Select(node => node.Name));
    }

    [Fact]
    public async Task ActivateFileCommand_OnFileNode_OpensItsCanonicalPath()
    {
        var opened = new List<string>();
        var explorer = CreateExplorer(serverName: "home", opened: opened);
        await explorer.RefreshAsync();
        var scripts = explorer.Roots.Single(node => node.Name == "scripts");
        scripts.IsExpanded = true;
        await WaitForConditionAsync(() => scripts.Children.Count == 2);
        var tool = scripts.Children.Single(node => node.Name == "tool.cs");

        tool.ActivateFileCommand.Execute(null);

        Assert.Equal(["scripts/tool.cs"], opened);
    }

    [Fact]
    public async Task RefreshAsync_WhenFolderWasExpanded_RestoresExpansionAndChildren()
    {
        var explorer = CreateExplorer(serverName: "home");
        await explorer.RefreshAsync();
        var scripts = explorer.Roots.Single(node => node.Name == "scripts");
        scripts.IsExpanded = true;
        await WaitForConditionAsync(() => scripts.Children.Count == 2);

        await explorer.RefreshAsync();

        var refreshed = explorer.Roots.Single(node => node.Name == "scripts");
        Assert.True(refreshed.IsExpanded);
        Assert.Equal(2, refreshed.Children.Count);
    }

    [Fact]
    public async Task RefreshAsync_WhenNoServerIsConnected_ClearsTree()
    {
        var explorer = CreateExplorer(serverName: null);
        await explorer.RefreshAsync();

        Assert.Empty(explorer.ServerName);
        Assert.Empty(explorer.Roots);
    }

    private static FileExplorerViewModel CreateExplorer(
        string? serverName,
        List<string>? opened = null,
        List<string>? listCalls = null)
    {
        opened ??= [];
        listCalls ??= [];
        var listings = new Dictionary<string, IReadOnlyList<DirectoryEntryView>>(StringComparer.Ordinal)
        {
            [""] =
            [
                new DirectoryEntryView("notes.txt", IsDirectory: false),
                new DirectoryEntryView("scripts", IsDirectory: true)
            ],
            ["scripts"] =
            [
                new DirectoryEntryView("tool.cs", IsDirectory: false),
                new DirectoryEntryView("farm.cs", IsDirectory: false)
            ]
        };
        return new FileExplorerViewModel(
            listDirectory: directory =>
            {
                listCalls.Add(directory);
                return Task.FromResult(listings.GetValueOrDefault(directory, []));
            },
            currentServerName: () => Task.FromResult(serverName),
            openFile: path =>
            {
                opened.Add(path);
                return Task.CompletedTask;
            });
    }

    private static async Task WaitForConditionAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }
}
