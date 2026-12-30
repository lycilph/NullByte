using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using System.Collections.ObjectModel;
using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation.Interfaces.Enhanced.Editor;

public sealed partial class EditorExplorerNodeViewModel : ObservableObject
{
    private readonly Func<EditorExplorerNodeViewModel, Task> loadChildren;
    private bool loading;

    public EditorExplorerNodeViewModel(
        string hostname,
        string name,
        string path,
        bool isDirectory,
        Func<EditorExplorerNodeViewModel, Task> loadChildren,
        bool isPlaceholder = false)
    {
        Hostname = hostname;
        Name = name;
        Path = path;
        IsDirectory = isDirectory;
        IsPlaceholder = isPlaceholder;
        this.loadChildren = loadChildren;
    }

    public string Hostname { get; }

    public string Name { get; }

    public string Path { get; }

    public bool IsPlaceholder { get; }

    public bool IsDirectory { get; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public void MarkLoaded() => IsLoaded = true;

    public ObservableCollection<EditorExplorerNodeViewModel> Children { get; } = [];

    public async Task EnsureLoadedAsync()
    {
        if (IsLoaded || loading)
            return;
        loading = true;
        try
        {
            await loadChildren(this).ConfigureAwait(false);
        }
        finally
        {
            loading = false;
        }
    }

    partial void OnIsExpandedChanged(bool value)
    {
        if (value)
            _ = EnsureLoadedSafeAsync();
    }

    private async Task EnsureLoadedSafeAsync()
    {
        try
        {
            await EnsureLoadedAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
        }
    }
}

public sealed partial class EditorExplorerViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly IDispatcher dispatcher;
    private readonly Action<EditorExplorerNodeViewModel> fileRequested;
    private int refreshVersion;
    private bool disposed;

    [ObservableProperty]
    public partial string RootHostname { get; private set; } = "home";

    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRoot))]
    public partial EditorExplorerNodeViewModel? Root { get; private set; }

    public bool HasRoot => Root is not null;

    public IReadOnlyList<EditorExplorerNodeViewModel> Roots => Root is null ? [] : [Root];

    public EditorExplorerViewModel(
        IGame game,
        IDispatcher dispatcher,
        Action<EditorExplorerNodeViewModel> fileRequested)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(fileRequested);
        this.game = game;
        this.dispatcher = dispatcher;
        this.fileRequested = fileRequested;
    }

    public void Dispose()
    {
        disposed = true;
        Interlocked.Increment(ref refreshVersion);
    }

    public Task RefreshAsync(string hostname, CancellationToken cancellationToken = default)
    {
        var expanded = CollectExpandedPaths(Root);
        return LoadServerAsync(hostname, expanded, cancellationToken);
    }

    public void RequestOpen(EditorExplorerNodeViewModel node)
    {
        if (!node.IsDirectory)
            fileRequested(node);
    }

    private async Task LoadServerAsync(
        string hostname,
        IReadOnlySet<string> expanded,
        CancellationToken cancellationToken)
    {
        if (disposed)
            return;
        var generation = Interlocked.Increment(ref refreshVersion);
        var normalizedHost = string.IsNullOrWhiteSpace(hostname) ? "home" : hostname.Trim();
        var listing = await game
            .QueryAsync(new GetDirectoryListingQuery(normalizedHost, string.Empty), cancellationToken)
            .ConfigureAwait(false);
        EditorExplorerNodeViewModel? root = null;
        await PostAsync(() =>
        {
            if (disposed || generation != Volatile.Read(ref refreshVersion))
                return;
            RootHostname = normalizedHost;
            if (listing is null)
            {
                Root = null;
                OnPropertyChanged(nameof(Roots));
                Status = $"Unable to list {normalizedHost}. Is it still discovered?";
                return;
            }

            Status = string.Empty;
            root = CreateNode(normalizedHost, normalizedHost, string.Empty, true);
            root.MarkLoaded();
            root.Children.Clear();
            root.IsExpanded = false;
            foreach (var child in BuildChildren(normalizedHost, listing.Directory, listing.Entries, expanded))
                root.Children.Add(child);
            Root = root;
            OnPropertyChanged(nameof(Roots));
            root.IsExpanded = true;
        }).ConfigureAwait(false);
        if (root is null)
            return;
        foreach (var target in expanded
                     .OrderBy(path => path.Count(character => character == '/'))
                     .ThenBy(path => path, StringComparer.Ordinal))
        {
            EditorExplorerNodeViewModel? node = null;
            await PostAsync(() => node = FindNode(root, target)).ConfigureAwait(false);
            if (node is { IsDirectory: true } && !node.IsLoaded)
                await node.EnsureLoadedAsync().ConfigureAwait(false);
        }
    }

    private List<EditorExplorerNodeViewModel> BuildChildren(
        string hostname,
        string parent,
        IReadOnlyList<DirectoryEntryQueryResult> entries,
        IReadOnlySet<string> expanded)
    {
        var nodes = new List<EditorExplorerNodeViewModel>(entries.Count);
        foreach (var entry in entries)
        {
            var path = string.IsNullOrEmpty(parent) ? entry.Name : parent + "/" + entry.Name;
            var node = CreateNode(hostname, entry.Name, path, entry.IsDirectory);
            if (entry.IsDirectory && expanded.Contains(path))
                node.IsExpanded = true;
            nodes.Add(node);
        }

        return nodes;
    }

    private EditorExplorerNodeViewModel CreateNode(string hostname, string name, string path, bool isDirectory)
    {
        var node = new EditorExplorerNodeViewModel(hostname, name, path, isDirectory, LoadChildrenAsync);
        if (isDirectory)
        {
            node.Children.Add(new EditorExplorerNodeViewModel(
                hostname,
                string.Empty,
                string.Empty,
                false,
                static _ => Task.CompletedTask,
                isPlaceholder: true));
        }

        return node;
    }

    private async Task LoadChildrenAsync(EditorExplorerNodeViewModel node)
    {
        if (disposed || !node.IsDirectory)
            return;
        var listing = await game
            .QueryAsync(new GetDirectoryListingQuery(node.Hostname, node.Path))
            .ConfigureAwait(false);
        await PostAsync(() =>
        {
            if (disposed)
                return;
            if (listing is null)
            {
                node.Children.Clear();
                return;
            }

            var expanded = CollectExpandedPaths(Root);
            var children = BuildChildren(node.Hostname, listing.Directory, listing.Entries, expanded);
            node.Children.Clear();
            foreach (var child in children)
                node.Children.Add(child);
            node.MarkLoaded();
        }).ConfigureAwait(false);
    }

    private Task PostAsync(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.Post(() =>
        {
            try
            {
                action();
            }
            finally
            {
                completion.TrySetResult();
            }
        });
        return completion.Task;
    }

    private static HashSet<string> CollectExpandedPaths(EditorExplorerNodeViewModel? node)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (node is null)
            return result;
        Collect(node);
        return result;

        void Collect(EditorExplorerNodeViewModel current)
        {
            if (current.IsDirectory && current.IsExpanded && current.Path.Length > 0)
                result.Add(current.Path);
            foreach (var child in current.Children)
                Collect(child);
        }
    }

    private static EditorExplorerNodeViewModel? FindNode(EditorExplorerNodeViewModel node, string path)
    {
        if (string.Equals(node.Path, path, StringComparison.Ordinal))
            return node;
        foreach (var child in node.Children)
        {
            var found = FindNode(child, path);
            if (found is not null)
                return found;
        }

        return null;
    }
}
