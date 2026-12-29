using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Views;
using NullByte.Presentation.Editor;
using NullByte.Scripting;
using NullByte.Scripting.Language;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Infrastructure;

internal sealed class FakeEditorScriptService : IEditorScriptService
{
    public List<(string Hostname, string Path, string Source)> Measurements { get; } = [];

    public List<(string Hostname, string Path, string[] Args, int Threads)> Starts { get; } = [];

    public List<int> Killed { get; } = [];

    public List<ScriptProcessInfo> RunningProcesses { get; } = [];

    public Func<string, string, string, ScriptRamResult>? MeasureHandler { get; set; }

    public Func<string, string, string, CancellationToken, Task<ScriptRamResult>>? AsyncMeasureHandler { get; set; }

    public Func<string, string, IReadOnlyList<string>, int, ScriptStartResult>? StartHandler { get; set; }

    public event Action<ScriptProcessInfo>? ProcessTerminated;

    public Task<ScriptRamResult> MeasureRamAsync(
        string hostname,
        string filename,
        string sourceText,
        CancellationToken cancellationToken = default)
    {
        Measurements.Add((hostname, filename, sourceText));
        if (AsyncMeasureHandler is not null)
            return AsyncMeasureHandler(hostname, filename, sourceText, cancellationToken);
        return Task.FromResult(
            MeasureHandler?.Invoke(hostname, filename, sourceText) ??
            ScriptRamResult.Success(1.6, breakdown: [new ScriptRamComponent("Base", 1.6)]));
    }

    public Task<ScriptStartResult> StartAsync(
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        CancellationToken cancellationToken = default)
    {
        Starts.Add((hostname, filename, args.ToArray(), threads));
        return Task.FromResult(
            StartHandler?.Invoke(hostname, filename, args, threads) ??
            ScriptStartResult.Success(100 + Starts.Count));
    }

    public Task<bool> KillAsync(int pid, CancellationToken cancellationToken = default)
    {
        Killed.Add(pid);
        return Task.FromResult(true);
    }

    public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) =>
        RunningProcesses
            .Where(process => string.Equals(process.Hostname, hostname, StringComparison.OrdinalIgnoreCase))
            .ToArray();

    public void Terminate(ScriptProcessInfo process) => ProcessTerminated?.Invoke(process);
}

internal sealed class FakeEditorDialogs : IEditorDialogs
{
    public Queue<bool> Results { get; } = new();

    public int Calls { get; private set; }

    public string LastMessage { get; private set; } = string.Empty;

    public Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmLabel,
        string cancelLabel,
        CancellationToken cancellationToken = default)
    {
        Calls++;
        LastMessage = message;
        return Task.FromResult(Results.Count > 0 && Results.Dequeue());
    }

    public Task ShowInformationAsync(
        string title,
        string message,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

internal sealed class FakeScriptLanguageService : IScriptLanguageService
{
    public ScriptLanguageRequest? LastRequest { get; private set; }

    public Func<ScriptLanguageRequest, ScriptCompletionResult>? CompletionHandler { get; set; }

    public Func<ScriptLanguageRequest, ScriptHoverResult?>? HoverHandler { get; set; }

    public Func<ScriptLanguageRequest, ScriptSignatureHelp?>? SignatureHandler { get; set; }

    public Func<ScriptLanguageRequest, ScriptDefinitionResult?>? DefinitionHandler { get; set; }

    public Task<ScriptCompletionResult> GetCompletionsAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default)
    {
        LastRequest = request;
        return Task.FromResult(
            CompletionHandler?.Invoke(request) ??
            new ScriptCompletionResult(request.DocumentId, request.DocumentVersion, request.CaretOffset, []));
    }

    public Task<ScriptHoverResult?> GetHoverAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default)
    {
        LastRequest = request;
        return Task.FromResult(HoverHandler?.Invoke(request));
    }

    public Task<ScriptSignatureHelp?> GetSignatureHelpAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default)
    {
        LastRequest = request;
        return Task.FromResult(SignatureHandler?.Invoke(request));
    }

    public Task<ScriptDefinitionResult?> GetDefinitionAsync(
        ScriptLanguageRequest request,
        CancellationToken cancellationToken = default)
    {
        LastRequest = request;
        return Task.FromResult(DefinitionHandler?.Invoke(request));
    }
}

internal sealed class EditorTestHost : IDisposable
{
    public static readonly ServerId HomeId = new("11111111-1111-1111-1111-111111111111");
    public static readonly ServerId N00dlesId = new("22222222-2222-2222-2222-222222222222");

    private long nextRevision = 10;

    public EditorTestHost(
        bool useSession = false,
        FakeEditorScriptService? scripts = null,
        FakeEditorDialogs? dialogs = null,
        FakeScriptLanguageService? language = null,
        NullByte.Presentation.Infrastructure.IDispatcher? dispatcher = null,
        bool forceAsyncQueries = false,
        TimeSpan? measurementPendingDelay = null)
    {
        Game = new FakeGame();
        Session = useSession ? new NullByte.Core.Runtime.GameSession(Game) : null;
        Scripts = scripts ?? new FakeEditorScriptService();
        Dialogs = dialogs ?? new FakeEditorDialogs();
        Language = language ?? new FakeScriptLanguageService();
        if (forceAsyncQueries)
        {
            Game.AsyncQueryHandler = async (query, cancellationToken) =>
            {
                await Task.Yield();
                cancellationToken.ThrowIfCancellationRequested();
                return HandleQuery(query);
            };
        }
        else
        {
            Game.QueryHandler = HandleQuery;
        }

        Game.SendHandler = HandleSend;
        Workspace = new EditorWorkspaceViewModel(
            Session ?? (IGame)Game,
            dispatcher ?? new ImmediateDispatcher(),
            Scripts,
            Dialogs,
            () => BackCount++,
            () => SettingsCount++,
            TimeSpan.Zero,
            Language,
            measurementPendingDelay);
        Game.Publish(CreateView(currentHost: "home"));
    }

    public FakeGame Game { get; }

    public NullByte.Core.Runtime.GameSession? Session { get; }

    public FakeEditorScriptService Scripts { get; }

    public FakeEditorDialogs Dialogs { get; }

    public FakeScriptLanguageService Language { get; }

    public EditorWorkspaceViewModel Workspace { get; }

    public Dictionary<(ServerId ServerId, string Path), (string Content, FileRevision Revision, DateTimeOffset ModifiedAt)> Files { get; } = [];

    public ServerId CurrentServerId { get; set; } = HomeId;

    public string CurrentHost { get; set; } = "home";

    public string CurrentDirectory { get; set; } = string.Empty;

    public Func<SaveServerFileCommand, CommandResult<FileWriteResult>?>? SaveInterceptor { get; set; }

    public Func<SaveServerFileCommand, Task<CommandResult<FileWriteResult>?>>? AsyncSaveInterceptor { get; set; }

    public Func<GetServerFileContentQuery, ServerFileContentQueryResult?>? ContentInterceptor { get; set; }

    public int BackCount { get; private set; }

    public int SettingsCount { get; private set; }

    public void AddFile(string path, string content, ServerId? serverId = null, string? hostname = null)
    {
        var id = serverId ?? HomeId;
        var revision = new FileRevision(Interlocked.Increment(ref nextRevision));
        Files[(id, path)] = (content, revision, DateTimeOffset.UnixEpoch.AddSeconds(revision.Value));
    }

    public void ReplaceServer(ServerId serverId, string hostname)
    {
        CurrentServerId = serverId;
        CurrentHost = hostname;
        Game.Publish(CreateView(currentHost: hostname));
    }

    public GameView CreateView(
        string currentHost = "home",
        string? currentDirectory = null,
        IEnumerable<string>? unlocks = null) =>
        FakeGame.CreateView(
            player: new PlayerView(0m, currentHost, currentHost, currentDirectory ?? CurrentDirectory, 1, 0d),
            unlocked: (unlocks ?? [UnlockIds.FilesManage, UnlockIds.ScriptsExecute]).ToImmutableArray());

    public void Dispose()
    {
        Workspace.Dispose();
        Session?.Dispose();
    }

    private object? HandleQuery(object query)
    {
        switch (query)
        {
            case GetServerDetailsQuery details:
                if (!TryResolveHost(details.Hostname, out var serverId, out var hostname))
                    return null;
                return new ServerDetailsQueryResult(
                    serverId, hostname, 0m, 0m, 1d, 1d, 1d, 1, 1d, 8d, true, []);
            case GetServerUsedRamQuery:
                return 2.5d;
            case GetServerFileContentQuery content:
                if (ContentInterceptor?.Invoke(content) is { } intercepted)
                    return intercepted;
                return Files.TryGetValue((content.ServerId, content.Path), out var file)
                    ? new ServerFileContentQueryResult(content.ServerId, HostFor(content.ServerId), content.Path, file.Content)
                    {
                        Revision = file.Revision,
                        ModifiedAt = file.ModifiedAt
                    }
                    : null;
            case GetServerFilesQuery files:
                return new ServerFilesQueryResult(
                    files.ServerId,
                    HostFor(files.ServerId),
                    Files.Keys.Where(key => key.ServerId == files.ServerId)
                        .Select(key => key.Path).Order(StringComparer.Ordinal).ToImmutableArray());
            case GetDirectoryListingQuery listing:
                if (!TryResolveHost(listing.Hostname, out var id, out var host))
                    return null;
                var prefix = listing.Directory.Length == 0 ? string.Empty : listing.Directory + "/";
                var entries = new List<DirectoryEntryQueryResult>();
                foreach (var fileKey in Files.Keys.Where(key => key.ServerId == id && key.Path.StartsWith(prefix, StringComparison.Ordinal)))
                {
                    var remainder = fileKey.Path[prefix.Length..];
                    var slash = remainder.IndexOf('/');
                    if (slash < 0)
                    {
                        if (!entries.Any(entry => entry.Name == remainder && !entry.IsDirectory))
                            entries.Add(new DirectoryEntryQueryResult(remainder, false));
                    }
                    else
                    {
                        var name = remainder[..slash];
                        if (!entries.Any(entry => entry.Name == name && entry.IsDirectory))
                            entries.Add(new DirectoryEntryQueryResult(name, true));
                    }
                }

                entries.Sort((left, right) =>
                {
                    var kind = right.IsDirectory.CompareTo(left.IsDirectory);
                    return kind != 0 ? kind : StringComparer.Ordinal.Compare(left.Name, right.Name);
                });
                return new DirectoryListingQueryResult(host, listing.Directory, entries.ToImmutableArray());
            default:
                throw new NotSupportedException(query.GetType().Name);
        }
    }

    private async Task<object?> HandleSend(object command, Actor actor)
    {
        if (command is not SaveServerFileCommand save)
            throw new NotSupportedException(command.GetType().Name);
        if (AsyncSaveInterceptor is not null && await AsyncSaveInterceptor(save) is { } asyncIntercepted)
            return asyncIntercepted;
        if (SaveInterceptor?.Invoke(save) is { } intercepted)
            return intercepted;
        var key = (save.ServerId, save.Path);
        if (save.ExpectedRevision is { } expected)
        {
            if (!Files.TryGetValue(key, out var current))
                return CommandResult<FileWriteResult>.Rejected("file-deleted", "The file no longer exists.");
            if (current.Revision != expected)
                return CommandResult<FileWriteResult>.Rejected("file-changed", "The file changed on disk.");
        }

        var revision = new FileRevision(Interlocked.Increment(ref nextRevision));
        var modified = DateTimeOffset.UnixEpoch.AddSeconds(revision.Value);
        Files[key] = (save.Content, revision, modified);
        await Task.CompletedTask;
        return CommandResult<FileWriteResult>.Success(
            new FileWriteResult(save.ServerId, HostFor(save.ServerId), save.Path, revision, modified));
    }

    private bool TryResolveHost(string hostname, out ServerId serverId, out string host)
    {
        if (string.Equals(hostname, "n00dles", StringComparison.OrdinalIgnoreCase))
        {
            serverId = N00dlesId;
            host = "n00dles";
            return true;
        }
        if (string.Equals(hostname, CurrentHost, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(hostname, "home", StringComparison.OrdinalIgnoreCase))
        {
            serverId = hostname.Equals("home", StringComparison.OrdinalIgnoreCase) && CurrentHost != "home"
                ? HomeId
                : CurrentServerId;
            host = string.Equals(hostname, "home", StringComparison.OrdinalIgnoreCase) ? "home" : CurrentHost;
            return true;
        }

        serverId = default;
        host = hostname;
        return false;
    }

    private string HostFor(ServerId serverId) =>
        serverId == N00dlesId ? "n00dles" : serverId == CurrentServerId ? CurrentHost : "home";
}
