using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Views;
using System.Collections.Immutable;
using System.Reactive.Linq;
using System.Reactive.Subjects;

namespace NullByte.Presentation.Tests.Infrastructure;

/// <summary>
/// In-memory IGame/IGameQueries fake serving a small virtual file system for
/// editor tests: profile, file content, server details and directory listings,
/// plus editor-file writes (with a fresh modification timestamp per write).
/// </summary>
internal sealed class FakeEditorGame : IGame, IGameQueries
{
    public static readonly Guid ServerId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    public static readonly Guid OtherServerId = Guid.Parse("00000000-0000-0000-0000-000000000002");

    private readonly Dictionary<string, (string Content, DateTimeOffset Modified)> files =
        new(StringComparer.Ordinal);
    private readonly HashSet<string> directories = new(StringComparer.Ordinal) { "" };
    private int writeCount;
    private long nextEventSequence;
    private readonly Subject<GameEvent> eventsSubject = new();

    public string Hostname { get; init; } = "home";

    public string CurrentDirectory { get; set; } = string.Empty;

    public Func<Task>? OnQuery { get; set; }

    public object? LastSubmittedCommand { get; private set; }

    public string? LastQueriedPath { get; private set; }

    public List<string> ListingQueries { get; } = [];

    public FakeEditorGame()
    {
        AddFile("notes.txt", "plain notes");
        AddFile("scripts/init.cs", "await nb.Server.HackAsync();");
        AddFile("scripts/util.cs", "class Util {}");
        AddDirectory("config");
        AddFile("config/settings.json", "{}");
    }

    public bool FileExists(string path) => files.ContainsKey(path);

    /// <summary>Removes a file without raising an event; tests emit the event themselves.</summary>
    public void RemoveFile(string path) => files.Remove(path);

    public string? ReadFile(string path) => files.TryGetValue(path, out var file) ? file.Content : null;

    public void AddFile(string path, string content)
    {
        files[path] = (content, NextModified());
        EnsureAncestors(path);
    }

    public void AddDirectory(string path)
    {
        directories.Add(path);
        EnsureAncestors(path + "/");
    }

    private void EnsureAncestors(string path)
    {
        var slash = path.IndexOf('/');
        while (slash >= 0)
        {
            directories.Add(path[..slash]);
            slash = path.IndexOf('/', slash + 1);
        }
    }

    private DateTimeOffset NextModified() =>
        DateTimeOffset.UnixEpoch.AddSeconds(++writeCount);

    private string ResolveWritePath(string path)
    {
        if (path.StartsWith('/'))
            return path[1..];
        return CurrentDirectory.Length == 0 ? path : CurrentDirectory + "/" + path;
    }

    public GameDynamicView Current { get; } = new(
        0, 0, ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, []);

    public IObservable<GameDynamicView> Views => Observable.Empty<GameDynamicView>();

    public IObservable<GameEvent> Events => eventsSubject;

    /// <summary>Publishes one file-change event as the real runtime would after a write.</summary>
    public void EmitFileChanged(string path, string kind = "changed", bool isDirectory = false)
    {
        eventsSubject.OnNext(new FileChangedEvent(
            ++nextEventSequence, ServerId, Hostname, path, kind, isDirectory));
    }

    public GameClock Clock { get; } = new();

    public Task<CommandResult<TResult>> SubmitAsync<TResult>(
        ICommand<TResult> command,
        Actor actor,
        CancellationToken cancellationToken = default)
    {
        LastSubmittedCommand = command;
        if (command is EditorFileCommand { Operation: EditorFileOperation.Write } write)
        {
            var resolved = ResolveWritePath(write.Path);
            var modified = NextModified();
            files[resolved] = (write.Content ?? string.Empty, modified);
            EnsureAncestors(resolved);
            directories.Remove(resolved);
            object result = new EditorFileResult(ServerId.ToString(), Hostname, resolved, write.Content!, modified);
            return Task.FromResult(CommandResult<TResult>.Success((TResult)result));
        }

        throw new NotSupportedException($"Command '{command.GetType().Name}' is not supported by FakeEditorGame.");
    }

    public async Task<TResult> QueryAsync<TResult>(
        IGameQuery<TResult> query,
        CancellationToken cancellationToken = default)
    {
        if (OnQuery is not null)
            await OnQuery();

        object? result = query switch
        {
            GetPlayerProfileQuery => new PlayerProfileView(
                ServerId, ServerId, CurrentDirectory, ImmutableArray.Create(ServerId)),
            GetFileContentQuery fileQuery => ReadFileContent(fileQuery),
            GetServerDetailsQuery detailsQuery => new ServerDetailsView(
                detailsQuery.ServerId,
                detailsQuery.ServerId == ServerId ? Hostname : "other",
                0, 0, 1, 1, 8, true, 1, 1, 1, false, []),
            GetNetworkOverviewQuery => new NetworkOverviewView(
                2,
                ImmutableArray.Create(
                    new NetworkServerSummaryView(ServerId, Hostname, [], IsCurrent: true, HasRootAccess: true),
                    new NetworkServerSummaryView(OtherServerId, "other", [], IsCurrent: false, HasRootAccess: true))),
            GetDirectoryListingQuery listingQuery => ReadListing(listingQuery),
            _ => throw new NotSupportedException($"Query '{query.GetType().Name}' is not supported by FakeEditorGame."),
        };

        return (TResult)result!;
    }

    private FileContentView? ReadFileContent(GetFileContentQuery query)
    {
        LastQueriedPath = query.Path;
        return files.TryGetValue(query.Path, out var file)
            ? new FileContentView(query.ServerId, query.Path, file.Content, file.Modified, file.Modified)
            : null;
    }

    private DirectoryListingView? ReadListing(GetDirectoryListingQuery query)
    {
        ListingQueries.Add(query.Directory);
        if (!directories.Contains(query.Directory))
            return null;

        static string ParentOf(string path)
        {
            var slash = path.LastIndexOf('/');
            return slash < 0 ? string.Empty : path[..slash];
        }

        static string NameOf(string path)
        {
            var slash = path.LastIndexOf('/');
            return slash < 0 ? path : path[(slash + 1)..];
        }

        var entries = new List<DirectoryEntryView>();
        foreach (var directory in directories
                     .Where(d => d.Length > 0 && ParentOf(d) == query.Directory)
                     .OrderBy(d => NameOf(d), StringComparer.Ordinal))
            entries.Add(new DirectoryEntryView(NameOf(directory), IsDirectory: true));
        foreach (var file in files.Keys
                     .Where(f => ParentOf(f) == query.Directory)
                     .OrderBy(f => NameOf(f), StringComparer.Ordinal))
            entries.Add(new DirectoryEntryView(NameOf(file), IsDirectory: false));

        return new DirectoryListingView(query.ServerId, query.Directory, entries.ToImmutableArray());
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
