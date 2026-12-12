using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;

namespace NullByte.ViewModels.Workspace;

/// <summary>Coordinates the alternate file-explorer/editor workspace and live script RAM indicators.</summary>
public partial class EditorWorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly IScriptLauncher scriptLauncher;
    private readonly SynchronizationContext? synchronizationContext;
    private bool isRefreshing;
    private int disposed;

    public EditorWorkspaceViewModel(EditorViewModel editor, IGameSession session, IScriptLauncher scriptLauncher)
    {
        Editor = editor ?? throw new ArgumentNullException(nameof(editor));
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        this.scriptLauncher = scriptLauncher ?? throw new ArgumentNullException(nameof(scriptLauncher));
        synchronizationContext = SynchronizationContext.Current;
        Editor.PropertyChanged += OnEditorPropertyChanged;
        scriptLauncher.ProcessStarted += OnProcessChanged;
        scriptLauncher.ProcessCompleted += OnProcessChanged;
        scriptLauncher.ProcessFailed += OnProcessFailed;
    }

    public EditorViewModel Editor { get; }
    public ObservableCollection<EditorWorkspaceEntryViewModel> Entries { get; } = [];

    [ObservableProperty] public partial string CurrentDirectory { get; private set; } = "/";
    [ObservableProperty] public partial string ServerName { get; private set; } = "No server";
    [ObservableProperty] public partial double TotalRamGb { get; private set; }
    [ObservableProperty] public partial double UsedRamGb { get; private set; }
    [ObservableProperty] public partial double? ScriptRamGb { get; private set; }
    [ObservableProperty] public partial string RamStatus { get; private set; } = "Connect to a server to view RAM.";
    [ObservableProperty] public partial bool IsBusy { get; private set; }

    public string RamCapacityDisplay => TotalRamGb > 0
        ? $"{UsedRamGb:0.0} / {TotalRamGb:0.0} GB"
        : "—";
    public string RamPercentageDisplay => TotalRamGb > 0
        ? $"{Math.Clamp(UsedRamGb / TotalRamGb * 100, 0, 100):0}%"
        : "—";
    public double RamPercentage => TotalRamGb > 0
        ? Math.Clamp(UsedRamGb / TotalRamGb * 100, 0, 100)
        : 0;
    public string ScriptRamDisplay => ScriptRamGb is { } cost ? $"{cost:0.0#} GB / thread" : "Not measured";

    [RelayCommand]
    private async Task RunScriptAsync()
    {
        if (string.IsNullOrWhiteSpace(Editor.FilePath))
        {
            RamStatus = "Open a script file before running it.";
            return;
        }

        if (Editor.IsDirty)
            await Editor.SaveFileCommand.ExecuteAsync(null);
        if (Editor.IsDirty)
        {
            RamStatus = "Save the script successfully before running it.";
            return;
        }

        IsBusy = true;
        try
        {
            var result = await scriptLauncher.StartAsync(Editor.DocumentServerName, Editor.FilePath, [], 1);
            RamStatus = result.Succeeded
                ? $"Started {Editor.DocumentName} as process {result.Pid}."
                : result.FailureMessage ?? "The script could not be started.";
            await RefreshAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (isRefreshing || Volatile.Read(ref disposed) != 0)
            return;

        isRefreshing = true;
        IsBusy = true;
        try
        {
            var queries = session.Queries;
            var game = session.Current;
            var profile = await queries.QueryAsync(new GetPlayerProfileQuery());
            if (!ReferenceEquals(game, session.Current) || profile.CurrentServerId is not { } serverId)
            {
                Entries.Clear();
                ServerName = "No server";
                TotalRamGb = UsedRamGb = 0;
                RamStatus = "Connect to a server to view RAM.";
                OnRamPropertiesChanged();
                return;
            }

            var server = await queries.QueryAsync(new GetServerDetailsQuery(serverId));
            if (!ReferenceEquals(game, session.Current) || server is null)
                return;

            ServerName = server.Hostname;
            TotalRamGb = server.RamGb;
            UsedRamGb = scriptLauncher.GetUsedRam(serverId);
            OnRamPropertiesChanged();

            var listing = await queries.QueryAsync(new GetDirectoryListingQuery(serverId, CurrentDirectory.Trim('/')));
            if (!ReferenceEquals(game, session.Current))
                return;

            Entries.Clear();
            if (listing is not null)
            {
                foreach (var entry in listing.Entries.OrderByDescending(item => item.IsDirectory).ThenBy(item => item.Name, StringComparer.Ordinal))
                {
                    var path = string.IsNullOrEmpty(CurrentDirectory.Trim('/'))
                        ? entry.Name
                        : CurrentDirectory.Trim('/') + "/" + entry.Name;
                    Entries.Add(new EditorWorkspaceEntryViewModel(entry.Name, path, entry.IsDirectory));
                }
            }

            await RefreshScriptRamAsync(server.Hostname);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            RamStatus = exception.Message;
        }
        finally
        {
            IsBusy = false;
            isRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task OpenEntryAsync(EditorWorkspaceEntryViewModel? entry)
    {
        if (entry is null)
            return;

        if (entry.IsDirectory)
        {
            CurrentDirectory = "/" + entry.Path.Trim('/');
            await RefreshAsync();
            return;
        }

        if (await Editor.OpenFileAsync("/" + entry.Path, createIfMissing: false))
        {
            var slash = entry.Path.LastIndexOf('/');
            CurrentDirectory = slash < 0 ? "/" : "/" + entry.Path[..slash];
            await RefreshAsync();
        }
    }

    [RelayCommand]
    private async Task GoUpAsync()
    {
        var path = CurrentDirectory.Trim('/');
        var slash = path.LastIndexOf('/');
        CurrentDirectory = slash < 0 ? "/" : "/" + path[..slash];
        await RefreshAsync();
    }

    private async Task RefreshScriptRamAsync(string hostname)
    {
        var path = Editor.FilePath.TrimStart('/');
        if (string.IsNullOrWhiteSpace(path))
        {
            ScriptRamGb = null;
            RamStatus = "Open a script to calculate its static RAM cost.";
            return;
        }

        var measured = await scriptLauncher.MeasureRamAsync(hostname, path);
        ScriptRamGb = measured.Succeeded ? measured.RamCost : null;
        RamStatus = measured.Succeeded
            ? "Static cost for one thread. Running processes are shown above."
            : measured.FailureMessage ?? "RAM estimate unavailable for this file.";
    }

    private void OnEditorPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorViewModel.FilePath))
            _ = RefreshAsync();
    }

    private void OnProcessChanged(ScriptProcessInfo _) => DispatchRefresh();
    private void OnProcessFailed(ScriptProcessInfo _, Exception __) => DispatchRefresh();

    private void DispatchRefresh()
    {
        if (synchronizationContext is null)
            return;
        synchronizationContext.Post(_ => _ = RefreshAsync(), null);
    }

    private void OnRamPropertiesChanged()
    {
        OnPropertyChanged(nameof(RamCapacityDisplay));
        OnPropertyChanged(nameof(RamPercentageDisplay));
        OnPropertyChanged(nameof(RamPercentage));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        Editor.PropertyChanged -= OnEditorPropertyChanged;
        scriptLauncher.ProcessStarted -= OnProcessChanged;
        scriptLauncher.ProcessCompleted -= OnProcessChanged;
        scriptLauncher.ProcessFailed -= OnProcessFailed;
    }
}

public sealed record EditorWorkspaceEntryViewModel(string Name, string Path, bool IsDirectory);
