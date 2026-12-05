using NullByte.Core.Content;
using NullByte.Core.GameSessions;
using NullByte.Core.Persistence;
using NullByte.ViewModels.Workspace;
using System.Collections.Immutable;
using System.IO;

namespace NullByte.Presentation.Tests;

public sealed class DeveloperToolsViewModelTests
{
    [Fact]
    public async Task SaveCommand_Succeeds_ShowsSavedSnapshotDetails()
    {
        var snapshot = CreateSnapshot();
        var session = new StubGameSession(snapshot);
        var store = new StubGameSaveStore();
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(session, store),
            new StubAuthoredContentLoader(CreateSuccessfulContentResult()));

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
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(session, store),
            new StubAuthoredContentLoader(CreateSuccessfulContentResult()));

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
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(new StubGameSession(CreateSnapshot()), store),
            new StubAuthoredContentLoader(CreateSuccessfulContentResult()));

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
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(new StubGameSession(CreateSnapshot()), store),
            new StubAuthoredContentLoader(CreateSuccessfulContentResult()));

        await viewModel.LoadCommand.ExecuteAsync(null);

        Assert.Equal("Load failed: The save file is invalid.", viewModel.StatusMessage);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task LoadContentCommand_Succeeds_ShowsLoadedDefinitionCountsWithoutChangingSession()
    {
        var session = new StubGameSession(CreateSnapshot());
        var result = CreateSuccessfulContentResult();
        var contentLoader = new StubAuthoredContentLoader(result);
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(session, new StubGameSaveStore()),
            contentLoader);

        await viewModel.LoadContentCommand.ExecuteAsync(null);

        Assert.Equal("Content load completed. The active game session was not changed.", viewModel.ContentStatusMessage);
        Assert.Contains("Content ID: nullbyte.default", viewModel.ContentDetails);
        Assert.Contains("Content version: 1.0.0", viewModel.ContentDetails);
        Assert.Contains("Servers: 1", viewModel.ContentDetails);
        Assert.Contains("Connections: 2", viewModel.ContentDetails);
        Assert.Contains("Capabilities: 3", viewModel.ContentDetails);
        Assert.Equal(1, contentLoader.CallCount);
        Assert.Null(session.RestoredSnapshot);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task LoadContentCommand_WhenContentIsInvalid_ShowsAllDiagnostics()
    {
        var result = new AuthoredContentLoadResult(
            false,
            "C:\\Content",
            null,
            null,
            0,
            0,
            0,
            0,
            0,
            0,
            [
                new AuthoredContentLoadDiagnostic("network.collection.required", "network.json", "servers", "The server collection is required."),
                new AuthoredContentLoadDiagnostic("progression.id.required", "progression.json", "capabilities[0].id", "An id is required.")
            ]);
        var viewModel = new DeveloperToolsViewModel(
            new GameSaveService(new StubGameSession(CreateSnapshot()), new StubGameSaveStore()),
            new StubAuthoredContentLoader(result));

        await viewModel.LoadContentCommand.ExecuteAsync(null);

        Assert.Equal("Content load failed with 2 diagnostic(s).", viewModel.ContentStatusMessage);
        Assert.Contains("network.collection.required", viewModel.ContentDetails);
        Assert.Contains("progression.id.required", viewModel.ContentDetails);
        Assert.False(viewModel.IsBusy);
    }

    private static AuthoredContentLoadResult CreateSuccessfulContentResult() =>
        new(true, "C:\\Content", "nullbyte.default", "1.0.0", 1, 2, 3, 4, 5, 6, []);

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
            ImmutableArray.Create(new GameSaveConnectionSnapshot(homeId, remoteId)),
            "nullbyte.default",
            "1.0.0");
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

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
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

    private sealed class StubAuthoredContentLoader(AuthoredContentLoadResult result) : IAuthoredContentLoader
    {
        public int CallCount { get; private set; }

        public Task<AuthoredContentLoadResult> LoadAndValidateAsync(CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(result);
        }
    }
}
