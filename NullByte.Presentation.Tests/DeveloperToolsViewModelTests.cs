using System.Collections.Immutable;
using System.IO;
using NullByte.Core.GameSessions;
using NullByte.Core.Persistence;
using NullByte.Infrastructure.Content;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class DeveloperToolsViewModelTests
{
    [Fact]
    public async Task SaveCommand_Succeeds_ShowsSavedSnapshotDetails()
    {
        var snapshot = CreateSnapshot();
        var session = new StubGameSession(snapshot);
        var store = new StubGameSaveStore();
        using var contentDirectory = new TemporaryContentDirectory();
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(session, store),
            new GameContentLoader(contentDirectory.Path));

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Equal(snapshot, store.SavedSnapshot);
        Assert.Equal("Save completed.", viewModel.StatusMessage);
        Assert.Contains("Elapsed game time: 00:01:05", viewModel.SnapshotDetails);
        Assert.Contains("Speed: 2x", viewModel.SnapshotDetails);
        Assert.Contains("Servers: 2", viewModel.SnapshotDetails);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task LoadCommand_Succeeds_ShowsRestoredSnapshotDetails()
    {
        var snapshot = CreateSnapshot();
        var session = new StubGameSession(CreateSnapshot() with { PlayerMoney = 0m });
        var store = new StubGameSaveStore { LoadedSnapshot = snapshot };
        using var contentDirectory = new TemporaryContentDirectory();
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(session, store),
            new GameContentLoader(contentDirectory.Path));

        await viewModel.LoadCommand.ExecuteAsync(null);

        Assert.Equal(snapshot, session.RestoredSnapshot);
        Assert.Equal("Load completed.", viewModel.StatusMessage);
        Assert.Contains("Money: $1,234.5", viewModel.SnapshotDetails);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task SaveCommand_WhenStoreFails_ShowsErrorAndRemainsUsable()
    {
        var store = new StubGameSaveStore
        {
            SaveException = new IOException("Disk is unavailable.")
        };
        using var contentDirectory = new TemporaryContentDirectory();
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(new StubGameSession(CreateSnapshot()), store),
            new GameContentLoader(contentDirectory.Path));

        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.Equal("Save failed: Disk is unavailable.", viewModel.StatusMessage);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task LoadCommand_WhenStoreFails_ShowsErrorAndRemainsUsable()
    {
        var store = new StubGameSaveStore
        {
            LoadException = new InvalidDataException("The save file is invalid.")
        };
        using var contentDirectory = new TemporaryContentDirectory();
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(new StubGameSession(CreateSnapshot()), store),
            new GameContentLoader(contentDirectory.Path));

        await viewModel.LoadCommand.ExecuteAsync(null);

        Assert.Equal("Load failed: The save file is invalid.", viewModel.StatusMessage);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task LoadContentCommand_Succeeds_ShowsLoadedDefinitionCountsWithoutChangingSession()
    {
        using var contentDirectory = new TemporaryContentDirectory();
        contentDirectory.WriteValidContent();
        var session = new StubGameSession(CreateSnapshot());
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(session, new StubGameSaveStore()),
            new GameContentLoader(contentDirectory.Path));

        await viewModel.LoadContentCommand.ExecuteAsync(null);

        Assert.Equal("Content load completed. The active game session was not changed.", viewModel.ContentStatusMessage);
        Assert.Contains("Servers: 1", viewModel.ContentDetails);
        Assert.Contains("Connections: 0", viewModel.ContentDetails);
        Assert.Contains("Capabilities: 0", viewModel.ContentDetails);
        Assert.Null(session.RestoredSnapshot);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task LoadContentCommand_WhenContentIsInvalid_ShowsAllDiagnostics()
    {
        using var contentDirectory = new TemporaryContentDirectory();
        contentDirectory.WriteValidContent();
        File.WriteAllText(
            Path.Combine(contentDirectory.Path, "network.json"),
            """{ "servers": null, "connections": [] }""");
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(new StubGameSession(CreateSnapshot()), new StubGameSaveStore()),
            new GameContentLoader(contentDirectory.Path));

        await viewModel.LoadContentCommand.ExecuteAsync(null);

        Assert.StartsWith("Content load failed with", viewModel.ContentStatusMessage);
        Assert.Contains("network.collection.required", viewModel.ContentDetails);
        Assert.False(viewModel.IsBusy);
    }

    private static GameSaveSnapshot CreateSnapshot()
    {
        var homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var remoteId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        return new GameSaveSnapshot(
            DateTimeOffset.Parse("2026-12-01T10:15:00Z"),
            1234.5m,
            TimeSpan.FromSeconds(65),
            2,
            ImmutableArray.Create(
                new GameSaveServerSnapshot(homeId, "home", 0m, 0m, 1, 1, 8, true),
                new GameSaveServerSnapshot(remoteId, "remote", 125m, 500m, 2, 3.5, 16, false)),
            ImmutableArray.Create(new GameSaveConnectionSnapshot(homeId, remoteId)));
    }

    private sealed class TemporaryContentDirectory : IDisposable
    {
        public TemporaryContentDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"NullByte-Presentation-Tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void WriteValidContent()
        {
            File.WriteAllText(
                System.IO.Path.Combine(Path, "manifest.json"),
                """{ "formatVersion": 1, "network": "network.json", "progression": "progression.json" }""");
            File.WriteAllText(
                System.IO.Path.Combine(Path, "network.json"),
                """{ "servers": [{ "hostname": "home", "maximumMoney": 0, "startingMoney": 0, "baseDifficulty": 1, "minimumSecurity": 1, "startingSecurity": 1, "requiredHackingLevel": 1, "growthParameter": 0, "maximumRam": 8, "hasRootAccess": true, "ports": [], "requiredPorts": 0 }], "connections": [] }""");
            File.WriteAllText(
                System.IO.Path.Combine(Path, "progression.json"),
                """{ "capabilities": [], "systems": [], "milestones": [], "programs": [] }""");
        }

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }

    private sealed class StubGameSession(GameSaveSnapshot snapshot) : IGameSession
    {
        public GameSaveSnapshot? RestoredSnapshot { get; private set; }

        public Task StartNewGameAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ResetAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PauseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ResumeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetSpeedMultiplierAsync(double multiplier, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<GameSessionSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromException<GameSessionSnapshot>(new NotSupportedException());

        public Task<GameSaveSnapshot> CaptureSaveSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(snapshot);

        public Task RestoreSaveSnapshotAsync(GameSaveSnapshot saveSnapshot, CancellationToken cancellationToken = default)
        {
            RestoredSnapshot = saveSnapshot;
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubGameSaveStore : IGameSaveStore
    {
        public GameSaveSnapshot? SavedSnapshot { get; private set; }
        public GameSaveSnapshot? LoadedSnapshot { get; init; }
        public Exception? SaveException { get; init; }
        public Exception? LoadException { get; init; }

        public Task SaveAsync(GameSaveSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            if (SaveException is not null)
                return Task.FromException(SaveException);

            SavedSnapshot = snapshot;
            return Task.CompletedTask;
        }

        public Task<GameSaveSnapshot> LoadAsync(CancellationToken cancellationToken = default)
        {
            if (LoadException is not null)
                return Task.FromException<GameSaveSnapshot>(LoadException);

            return Task.FromResult(LoadedSnapshot ?? throw new InvalidOperationException("No snapshot configured."));
        }
    }
}
