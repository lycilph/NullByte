using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using System.Collections.ObjectModel;

namespace NullByte.ViewModels.Editor;

public enum ExplorerNodeKind
{
    Folder,
    Script,
    Text,
    Markdown,
    Json,
    GenericFile,
}

/// <summary>One node in the Explorer tree. Directory children load lazily on expansion.</summary>
public partial class ExplorerNodeViewModel : ObservableObject
{
    private readonly Func<ExplorerNodeViewModel, Task>? loadChildren;
    private bool isLoadingChildren;

    public ExplorerNodeViewModel(
        string name,
        string path,
        bool isDirectory,
        Func<ExplorerNodeViewModel, Task>? loadChildren = null,
        bool isRoot = false)
    {
        Name = name;
        Path = path;
        IsDirectory = isDirectory;
        this.loadChildren = loadChildren;
        IsRoot = isRoot;
        Kind = isDirectory ? ExplorerNodeKind.Folder : Classify(name);
    }

    public string Name { get; }

    /// <summary>Canonical server-root-relative path ("" for the root).</summary>
    public string Path { get; }

    public bool IsDirectory { get; }

    public bool IsRoot { get; }

    public ExplorerNodeKind Kind { get; }

    public string BadgeText => Path.ToLowerInvariant() switch
    {
        var p when p.EndsWith(".cx") => "CX",
        var p when p.EndsWith(".cs") => "CS",
        _ => Kind switch
        {
            ExplorerNodeKind.Text => "TXT",
            ExplorerNodeKind.Markdown => "MD",
            ExplorerNodeKind.Json => "{}",
            _ => string.Empty,
        },
    };

    public ObservableCollection<ExplorerNodeViewModel> Children { get; } = [];

    [ObservableProperty]
    public partial bool HasLoadedChildren { get; private set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public static ExplorerNodeKind Classify(string name) => name.ToLowerInvariant() switch
    {
        var n when n.EndsWith(".cs") || n.EndsWith(".cx") => ExplorerNodeKind.Script,
        var n when n.EndsWith(".txt") => ExplorerNodeKind.Text,
        var n when n.EndsWith(".md") => ExplorerNodeKind.Markdown,
        var n when n.EndsWith(".json") => ExplorerNodeKind.Json,
        _ => ExplorerNodeKind.GenericFile,
    };

    public async Task EnsureChildrenLoadedAsync()
    {
        if (HasLoadedChildren || isLoadingChildren || loadChildren is null)
            return;

        isLoadingChildren = true;
        try
        {
            await loadChildren(this);
            HasLoadedChildren = true;
        }
        finally
        {
            isLoadingChildren = false;
        }
    }

    partial void OnIsExpandedChanged(bool value)
    {
        if (value)
            _ = EnsureChildrenLoadedAsync();
    }

    internal void MarkChildrenLoaded() => HasLoadedChildren = true;
}

/// <summary>
/// Explorer tree over the currently connected server's virtual files only.
/// Documents keep their own origin-server reference; browsing never switches server.
/// One lazily-expanded directory level per query (spec §8.2); no recursive walk.
/// </summary>
public partial class ExplorerViewModel : ObservableObject
{
    private readonly IGameSession? session;
    private Guid? currentServerId;

    public ExplorerViewModel(IGameSession? session = null)
    {
        this.session = session;
        RootItems = [];
    }

    /// <summary>Raised with the canonical path when a file node is selected.</summary>
    public event Action<string>? FileSelected;

    public ObservableCollection<ExplorerNodeViewModel> RootItems { get; }

    [ObservableProperty]
    public partial ExplorerNodeViewModel? Root { get; private set; }

    [ObservableProperty]
    public partial ExplorerNodeViewModel? SelectedNode { get; private set; }

    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    /// <summary>Loads (or reloads) the root for the currently connected server.</summary>
    public async Task LoadRootAsync()
    {
        if (session is null)
        {
            StatusText = "No game session.";
            return;
        }

        try
        {
            var queries = session.Queries;
            var profile = await queries.QueryAsync(new GetPlayerProfileQuery());
            if (profile.CurrentServerId is not { } serverId)
            {
                currentServerId = null;
                Root = null;
                RootItems.Clear();
                StatusText = "Not connected to a server.";
                return;
            }

            currentServerId = serverId;
            var server = await queries.QueryAsync(new GetServerDetailsQuery(serverId));
            var hostname = server?.Hostname ?? serverId.ToString();
            var root = new ExplorerNodeViewModel(hostname, string.Empty, isDirectory: true, LoadChildrenAsync, isRoot: true);
            Root = root;
            RootItems.Clear();
            RootItems.Add(root);
            StatusText = $"Connected to {hostname}.";
            await root.EnsureChildrenLoadedAsync();
            root.IsExpanded = true;
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            StatusText = exception.Message;
        }
    }

    /// <summary>Refreshes the tree, preserving expansion and selection where possible.</summary>
    public async Task RefreshAsync()
    {
        var expandedPaths = new HashSet<string>(StringComparer.Ordinal);
        var selectedPath = SelectedNode?.Path;
        CollectExpanded(Root, expandedPaths);

        await LoadRootAsync();
        if (Root is null)
            return;

        foreach (var path in expandedPaths.OrderBy(p => p.Length))
        {
            var node = FindByPath(Root, path);
            if (node is not null && node.IsDirectory && !node.IsRoot)
            {
                node.IsExpanded = true;
                await node.EnsureChildrenLoadedAsync();
            }
        }

        if (selectedPath is not null)
        {
            var selected = FindByPath(Root, selectedPath);
            if (selected is not null)
                SelectedNode = selected;
        }
    }

    /// <summary>Expands the ancestors of <paramref name="directoryPath"/> ("" = root) and loads each level.</summary>
    public async Task ExpandToPathAsync(string directoryPath)
    {
        if (Root is null)
            await LoadRootAsync();
        if (Root is null || session is null)
            return;

        var node = Root;
        if (directoryPath.Length == 0)
        {
            await node.EnsureChildrenLoadedAsync();
            return;
        }

        foreach (var segment in directoryPath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            await node.EnsureChildrenLoadedAsync();
            var child = node.Children.FirstOrDefault(c =>
                c.IsDirectory && string.Equals(c.Name, segment, StringComparison.Ordinal));
            if (child is null)
                return;
            child.IsExpanded = true;
            node = child;
        }

        await node.EnsureChildrenLoadedAsync();
    }

    /// <summary>Selection changed in the view: remember it and open files.</summary>
    public void SelectNode(ExplorerNodeViewModel? node)
    {
        if (SelectedNode is not null && !ReferenceEquals(SelectedNode, node))
            SelectedNode.IsSelected = false;

        SelectedNode = node;
        if (node is null)
            return;

        node.IsSelected = true;
        if (!node.IsDirectory && !node.IsRoot)
            FileSelected?.Invoke(node.Path);
    }

    private async Task LoadChildrenAsync(ExplorerNodeViewModel node)
    {
        if (session is null || currentServerId is not { } serverId)
            return;

        var listing = await session.Queries.QueryAsync(new GetDirectoryListingQuery(serverId, node.Path));
        node.Children.Clear();
        if (listing is null)
            return;

        foreach (var entry in listing.Entries)
        {
            var childPath = node.Path.Length == 0 ? entry.Name : node.Path + "/" + entry.Name;
            var child = new ExplorerNodeViewModel(entry.Name, childPath, entry.IsDirectory, LoadChildrenAsync);
            node.Children.Add(child);
        }
    }

    private static void CollectExpanded(ExplorerNodeViewModel? node, HashSet<string> into)
    {
        if (node is null)
            return;
        if (node.IsExpanded && !node.IsRoot)
            into.Add(node.Path);
        foreach (var child in node.Children)
            CollectExpanded(child, into);
    }

    private static ExplorerNodeViewModel? FindByPath(ExplorerNodeViewModel root, string path)
    {
        if (string.Equals(root.Path, path, StringComparison.Ordinal))
            return root;
        foreach (var child in root.Children)
        {
            var found = FindByPath(child, path);
            if (found is not null)
                return found;
        }
        return null;
    }
}
