using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime.Queries;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// The editor's left file browser: a lazily loaded directory tree for the server the
/// player is currently connected to. Listing and server-name resolution are supplied
/// by the owning <see cref="EditorViewModel"/> (which has the game session); this type
/// only owns tree state and expansion/activation presentation behaviour.
/// </summary>
public partial class FileExplorerViewModel : ObservableObject
{
    private readonly Func<string, Task<IReadOnlyList<DirectoryEntryView>>> listDirectory;
    private readonly Func<Task<string?>> currentServerName;
    private readonly Func<string, Task> openFile;
    private readonly Func<string, bool>? isOpenDirty;
    private bool isRefreshing;

    public FileExplorerViewModel(
        Func<string, Task<IReadOnlyList<DirectoryEntryView>>> listDirectory,
        Func<Task<string?>> currentServerName,
        Func<string, Task> openFile,
        Func<string, bool>? isOpenDirty = null)
    {
        this.listDirectory = listDirectory ?? throw new ArgumentNullException(nameof(listDirectory));
        this.currentServerName = currentServerName ?? throw new ArgumentNullException(nameof(currentServerName));
        this.openFile = openFile ?? throw new ArgumentNullException(nameof(openFile));
        this.isOpenDirty = isOpenDirty;
    }

    public System.Collections.ObjectModel.ObservableCollection<FileTreeNodeViewModel> Roots { get; } = [];

    [ObservableProperty]
    public partial string ServerName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>
    /// Re-lists the connected server from the root, restoring previously expanded
    /// folders. Safe to call when no game session/server is available (tree clears).
    /// </summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (isRefreshing)
            return;
        isRefreshing = true;
        IsLoading = true;
        try
        {
            var expandedPaths = new List<string>();
            CollectExpanded(Roots, expandedPaths);

            ServerName = await currentServerName().ConfigureAwait(true) ?? string.Empty;
            Roots.Clear();
            if (ServerName.Length == 0)
                return;

            foreach (var node in await LoadChildrenAsync(string.Empty).ConfigureAwait(true))
                Roots.Add(node);

            foreach (var path in expandedPaths)
                await ExpandPathAsync(Roots, path).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            Roots.Clear();
            ServerName = string.Empty;
        }
        finally
        {
            isRefreshing = false;
            IsLoading = false;
        }
    }

    internal async Task<IReadOnlyList<FileTreeNodeViewModel>> LoadChildrenAsync(string directory)
    {
        var entries = await listDirectory(directory).ConfigureAwait(true);
        return entries
            .OrderByDescending(entry => entry.IsDirectory)
            .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .Select(entry => CreateNode(entry, directory))
            .ToArray();
    }

    private FileTreeNodeViewModel CreateNode(DirectoryEntryView entry, string parentPath)
    {
        var path = parentPath.Length == 0 ? entry.Name : $"{parentPath}/{entry.Name}";
        var node = new FileTreeNodeViewModel(
            entry.Name,
            path,
            entry.IsDirectory,
            loadChildren: async current => await LoadChildrenAsync(current.Path).ConfigureAwait(true),
            fileActivated: activated => _ = OpenNodeFileAsync(activated.Path))
        {
            IsOpenDirty = isOpenDirty?.Invoke(path) ?? false
        };
        return node;
    }

    private async Task OpenNodeFileAsync(string path)
    {
        try
        {
            await openFile(path).ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Could not open explorer file '{0}': {1}", path, exception);
        }
    }

    private static void CollectExpanded(
        IEnumerable<FileTreeNodeViewModel> nodes,
        List<string> expandedPaths)
    {
        foreach (var node in nodes)
        {
            if (node.IsDirectory && node.IsExpanded)
                expandedPaths.Add(node.Path);
            CollectExpanded(node.Children, expandedPaths);
        }
    }

    private static async Task ExpandPathAsync(
        IEnumerable<FileTreeNodeViewModel> nodes,
        string path)
    {
        foreach (var node in nodes)
        {
            if (!node.IsDirectory)
                continue;
            if (string.Equals(node.Path, path, StringComparison.Ordinal) ||
                path.StartsWith(node.Path + "/", StringComparison.Ordinal))
            {
                node.IsExpanded = true;
                await node.LoadAsync().ConfigureAwait(true);
                if (!string.Equals(node.Path, path, StringComparison.Ordinal))
                    await ExpandPathAsync(node.Children, path).ConfigureAwait(true);
                return;
            }
        }
    }
}

/// <summary>One file or folder in the explorer tree; folders load their children lazily on first expansion.</summary>
public partial class FileTreeNodeViewModel : ObservableObject
{
    private readonly Func<FileTreeNodeViewModel, Task<IReadOnlyList<FileTreeNodeViewModel>>> loadChildren;
    private readonly Action<FileTreeNodeViewModel> fileActivated;

    public FileTreeNodeViewModel(
        string name,
        string path,
        bool isDirectory,
        Func<FileTreeNodeViewModel, Task<IReadOnlyList<FileTreeNodeViewModel>>> loadChildren,
        Action<FileTreeNodeViewModel> fileActivated)
    {
        Name = name;
        Path = path;
        IsDirectory = isDirectory;
        this.loadChildren = loadChildren ?? throw new ArgumentNullException(nameof(loadChildren));
        this.fileActivated = fileActivated ?? throw new ArgumentNullException(nameof(fileActivated));
    }

    public string Name { get; }

    /// <summary>Server-root-relative virtual path (for example <c>scripts/tool.cs</c>).</summary>
    public string Path { get; }

    public bool IsDirectory { get; }

    public System.Collections.ObjectModel.ObservableCollection<FileTreeNodeViewModel> Children { get; } = [];

    public string IconLabel => IsDirectory ? string.Empty : EditorDocumentViewModel.GetIconLabel(Name);

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    /// <summary>Open-dirty marker, evaluated by the owner when the tree is (re)loaded.</summary>
    [ObservableProperty]
    public partial bool IsOpenDirty { get; set; }

    [RelayCommand]
    private void ActivateFile()
    {
        if (!IsDirectory)
            fileActivated(this);
    }

    internal async Task LoadAsync()
    {
        if (IsLoaded || !IsDirectory)
            return;
        IsLoaded = true;
        try
        {
            Children.Clear();
            foreach (var child in await loadChildren(this).ConfigureAwait(true))
                Children.Add(child);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            IsLoaded = false;
        }
    }

    partial void OnIsExpandedChanged(bool value)
    {
        if (value)
            _ = LoadAsync();
    }
}
