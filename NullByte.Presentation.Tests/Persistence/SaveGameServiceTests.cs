using NullByte.Core.Gameplay;
using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;
using System.Reactive.Concurrency;
using System.Text.Json;

namespace NullByte.Presentation.Tests.Persistence;

public sealed class SaveGameServiceTests
{
    private static readonly GameLoopOptions LoopOptions = new()
    {
        FixedStep = TimeSpan.FromHours(1),
        MaxStepsPerIteration = 1,
        MaxBatchSize = 32
    };

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SaveGameService_SaveThenLoad_RoundTripsStateAndSnapshot()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var original = CreateRuntime(time);
        await original.SendAsync(new EarnMoneyCommand(42m), Actor.Terminal, TestCancellation);
        await original.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        await original.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, TestCancellation);
        await original.SendAsync(new MakeDirectoryCommand("notes"), Actor.Terminal, TestCancellation);
        await original.SendAsync(new WriteFileCommand("notes/a.txt", "alpha"), Actor.Terminal, TestCancellation);
        await original.SendAsync(new ChangeDirectoryCommand("notes"), Actor.Terminal, TestCancellation);
        await original.SendAsync(
            new ApplyRuleCommand(
                EventRules.ReadHardwareAdvertId,
                new FileRead(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath)),
            Actor.System,
            TestCancellation);
        await original.SendAsync(new MarkNarrativeSeenCommand(1), Actor.Terminal, TestCancellation);
        await original.SendAsync(new SetSimulationSpeedCommand(2), Actor.Terminal, TestCancellation);
        await original.SendAsync(new SetPausedCommand(true), Actor.Terminal, TestCancellation);

        var savedSnapshot = await original.QueryAsync(new GetSaveSnapshotQuery(), TestCancellation);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        await service.SaveAsync(original, "slot-1", TestCancellation);

        var path = Path.Combine(directory.Path, "slot-1.json");
        Assert.True(File.Exists(path));
        var json = await File.ReadAllTextAsync(path, TestCancellation);
        Assert.Contains("\"version\": 14", json, StringComparison.Ordinal);
        Assert.Contains("\"skills\"", json, StringComparison.Ordinal);

        await original.SendAsync(new EarnMoneyCommand(99m), Actor.Terminal, TestCancellation);
        Assert.Equal(141m, original.Current.Player.Money);

        var loadedGame = await service.LoadAsync("slot-1", TestCancellation);
        try
        {
            var loaded = Assert.IsType<GameRuntime>(loadedGame);
            Assert.NotSame(original, loaded);
            Assert.Equal(42m, original.Current.Player.Money - 99m);
            Assert.Equal(42m, loaded.Current.Player.Money);
            Assert.Equal("n00dles", loaded.Current.Player.CurrentServer);
            Assert.Equal("notes", loaded.Current.Player.CurrentDirectory);
            Assert.True(loaded.Clock.IsPaused);
            Assert.Equal(2d, loaded.Clock.Speed);
            Assert.Contains(UnlockIds.HardwareCommand, loaded.Current.Unlocks.Unlocked);

            var loadedSnapshot = await loaded.QueryAsync(new GetSaveSnapshotQuery(), TestCancellation);
            AssertSnapshotsEqual(savedSnapshot, loadedSnapshot);
            var file = await loaded.QueryAsync(
                new GetFileContentQuery("n00dles", "notes/a.txt"),
                TestCancellation);
            Assert.NotNull(file);
            Assert.Equal("alpha", file.Content);
        }
        finally
        {
            (loadedGame as IDisposable)?.Dispose();
        }
    }

    [Fact]
    public async Task SaveGameService_Save_PreservesCurrentJsonShape()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var original = CreateRuntime(time);
        await original.SendAsync(new EarnMoneyCommand(100m), Actor.Terminal, TestCancellation);
        await original.SendAsync(
            new StartStudyCommand("algorithms", Mode: ActivityMode.Background),
            Actor.Terminal,
            TestCancellation);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        await service.SaveAsync(original, "shape", TestCancellation);

        var json = await File.ReadAllTextAsync(Path.Combine(directory.Path, "shape.json"), TestCancellation);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal(
            [
                "version", "mode", "clock", "randomState", "player", "servers", "files", "directories",
                "activity", "companies", "factions", "augmentations", "hardware", "programs", "botnet",
                "chronicle"
            ],
            root.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(["elapsed", "speed", "isPaused"], PropertyNames(root.GetProperty("clock")));
        Assert.Equal(
            [
                "money", "skills", "homeServerId", "currentServerId", "currentDirectory",
                "discoveredServers"
            ],
            PropertyNames(root.GetProperty("player")));
        Assert.Equal(
            ["serverId", "hostname", "isCloudServer", "ramGb", "money", "security", "openPorts", "hasRootAccess", "hasBackdoor"],
            PropertyNames(root.GetProperty("servers")[0]));
        Assert.Equal(["serverId", "path", "content"], PropertyNames(root.GetProperty("files")[0]));
        Assert.Equal(["serverId", "path"], PropertyNames(root.GetProperty("directories")[0]));
        Assert.Equal(
            [
                "target", "mode", "elapsed", "moneySpent", "moneyEarned",
                "factionReputationGained", "companyReputationGained", "experienceGained"
            ],
            PropertyNames(root.GetProperty("activity")));
        var target = root.GetProperty("activity").GetProperty("target");
        Assert.Equal(["kind", "courseId", "facilityId"], PropertyNames(target));
        Assert.Equal("study", target.GetProperty("kind").GetString());
        Assert.Equal(["companies"], PropertyNames(root.GetProperty("companies")));
        Assert.Equal(
            ["id", "reputation", "isEmployed", "careerId", "rankId"],
            PropertyNames(root.GetProperty("companies").GetProperty("companies")[0]));
        Assert.Equal(["factions"], PropertyNames(root.GetProperty("factions")));
        Assert.Equal(
            ["id", "isInvited", "isJoined", "reputation", "favor"],
            PropertyNames(root.GetProperty("factions").GetProperty("factions")[0]));
        Assert.Equal(
            ["installed", "queued", "installCount"],
            PropertyNames(root.GetProperty("augmentations")));
        Assert.Equal(["permanentOwned", "runOwned"], PropertyNames(root.GetProperty("hardware")));
        Assert.Equal(["owned"], PropertyNames(root.GetProperty("programs")));
        Assert.Equal(["nodes", "totalEarned"], PropertyNames(root.GetProperty("botnet")));
        Assert.Equal(
            [
                "permanentCompletedRules", "runCompletedRules", "permanentUnlocks", "runUnlocks",
                "nextEntryId", "entries", "discoveries", "queuedDialogueScenes",
                "completedDialogueEntries", "dialoguePaths"
            ],
            PropertyNames(root.GetProperty("chronicle")));
    }

    [Fact]
    public async Task SaveGameService_SaveThenLoad_RoundTripsCloudServersAndStableIds()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var original = CreateRuntime(time);
        await original.SendAsync(new EarnMoneyCommand(500_000m), Actor.Terminal, TestCancellation);
        await original.SendAsync(new PurchaseCloudServerCommand("my-cloud", 8), Actor.Terminal, TestCancellation);
        var cloud = await original.QueryAsync(new GetCloudServersQuery(), TestCancellation);
        var serverId = Assert.Single(cloud.Servers).ServerId;
        await original.SendAsync(new RenameCloudServerCommand(serverId, "renamed-cloud"), Actor.Terminal, TestCancellation);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        await service.SaveAsync(original, "cloud", TestCancellation);

        var json = await File.ReadAllTextAsync(Path.Combine(directory.Path, "cloud.json"), TestCancellation);
        Assert.Contains("\"version\": 14", json, StringComparison.Ordinal);
        Assert.Contains("\"isCloudServer\": true", json, StringComparison.Ordinal);
        Assert.Contains($"\"serverId\": \"{serverId.Value}\"", json, StringComparison.Ordinal);

        var loadedGame = await service.LoadAsync("cloud", TestCancellation);
        try
        {
            var loaded = Assert.IsType<GameRuntime>(loadedGame);
            var loadedCloud = await loaded.QueryAsync(new GetCloudServersQuery(), TestCancellation);
            var server = Assert.Single(loadedCloud.Servers);
            Assert.Equal(serverId, server.ServerId);
            Assert.Equal("renamed-cloud", server.Hostname);
            Assert.Equal(8, server.RamGb);
            Assert.Equal(400_000m, (await loaded.QueryAsync(new GetMoneyQuery(), TestCancellation)));
            Assert.NotNull(await loaded.QueryAsync(new GetServerDetailsQuery("renamed-cloud"), TestCancellation));
        }
        finally
        {
            (loadedGame as IDisposable)?.Dispose();
        }
    }

    [Fact]
    public async Task SaveGameService_SaveThenLoad_RoundTripsProgramServerPortAndRootState()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var original = CreateRuntime(time);
        await original.SendAsync(new EarnMoneyCommand(1_000m), Actor.Terminal, TestCancellation);
        await original.SendAsync(new PurchaseProgramCommand("brutessh"), Actor.Terminal, TestCancellation);
        await original.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        await original.SendAsync(new ConnectCommand("kiosk-04"), Actor.Terminal, TestCancellation);
        await original.SendAsync(new SetHackingLevelCommand(5), Actor.Ui, TestCancellation);
        await original.SendAsync(new OpenServerPortCommand(ServerPort.Ssh), Actor.Terminal, TestCancellation);
        await original.SendAsync(new NukeCommand(), Actor.Terminal, TestCancellation);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        await service.SaveAsync(original, "network", TestCancellation);
        var loadedGame = await service.LoadAsync("network", TestCancellation);
        try
        {
            var loaded = (GameRuntime)loadedGame;
            var catalog = await loaded.QueryAsync(new GetProgramCatalogQuery(), TestCancellation);
            Assert.True(Assert.Single(catalog.Offers, offer => offer.Id == GameContent.BruteSshProgramId).IsOwned);
            var details = await loaded.QueryAsync(new GetServerDetailsQuery("kiosk-04"), TestCancellation);
            Assert.NotNull(details);
            Assert.Equal([ServerPort.Ssh], details.OpenPorts);
            Assert.True(details.HasRootAccess);
            Assert.False(details.HasBackdoor);
            var loadedSnapshot = await loaded.QueryAsync(new GetSaveSnapshotQuery(), TestCancellation);
            var savedKiosk = Assert.Single(loadedSnapshot.Servers, server => server.Hostname == "kiosk-04");
            Assert.Equal([ServerPort.Ssh], savedKiosk.OpenPorts);
            Assert.True(savedKiosk.HasRootAccess);
            Assert.False(savedKiosk.HasBackdoor);
            Assert.Equal([GameContent.BruteSshProgramId], loadedSnapshot.Programs.Owned);
        }
        finally
        {
            (loadedGame as IDisposable)?.Dispose();
        }
    }

    [Fact]
    public async Task SaveGameService_SaveThenLoad_ActiveStudyRoundTripsModeAndActivity()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var original = CreateRuntime(time);
        Assert.True((await original.SendAsync(new EarnMoneyCommand(100m), Actor.Terminal, TestCancellation)).IsSuccess);
        Assert.True((await original.SendAsync(
            new StartStudyCommand("algorithms", Mode: ActivityMode.Background),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        var savedSnapshot = await original.QueryAsync(new GetSaveSnapshotQuery(), TestCancellation);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        await service.SaveAsync(original, "study", TestCancellation);

        var json = await File.ReadAllTextAsync(Path.Combine(directory.Path, "study.json"), TestCancellation);
        Assert.Contains("\"activity\"", json, StringComparison.Ordinal);
        Assert.Contains("\"background\"", json, StringComparison.Ordinal);
        var loadedGame = await service.LoadAsync("study", TestCancellation);
        try
        {
            var loaded = (GameRuntime)loadedGame;
            Assert.Equal(savedSnapshot.Activity!.Target, loaded.Current.Activity!.Target);
            Assert.Equal(
                new ActivityTarget.Study("algorithms", "rothman-university"),
                loaded.Current.Activity.Target);
            Assert.Equal(ActivityMode.Background, loaded.Current.Activity.Mode);
            var loadedSnapshot = await loaded.QueryAsync(new GetSaveSnapshotQuery(), TestCancellation);
            AssertSnapshotsEqual(savedSnapshot, loadedSnapshot);
        }
        finally
        {
            (loadedGame as IDisposable)?.Dispose();
        }
    }

    [Theory]
    [InlineData("study")]
    [InlineData("crime")]
    [InlineData("company")]
    [InlineData("faction")]
    public async Task SaveGameService_SaveThenLoad_ActivityTargetRoundTripsAllKinds(string kind)
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var original = CreateRuntime(time);
        Assert.True((await original.SendAsync(
            new EarnMoneyCommand(1_000m),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        switch (kind)
        {
            case "study":
                Assert.True((await original.SendAsync(
                    new StartStudyCommand("algorithms"),
                    Actor.Terminal,
                    TestCancellation)).IsSuccess);
                break;
            case "crime":
                Assert.True((await original.SendAsync(
                    new StartCrimeCommand(GameContent.MugCrimeId),
                    Actor.Terminal,
                    TestCancellation)).IsSuccess);
                break;
            case "company":
                Assert.True((await original.SendAsync(
                    new ApplyForCompanyCommand("pixelworks", "software"),
                    Actor.Terminal,
                    TestCancellation)).IsSuccess);
                Assert.True((await original.SendAsync(
                    new StartCompanyWorkCommand("pixelworks", "software"),
                    Actor.Terminal,
                    TestCancellation)).IsSuccess);
                break;
            case "faction":
                Assert.True((await original.SendAsync(
                    new JoinFactionCommand(GameContent.TestLabFactionId),
                    Actor.Terminal,
                    TestCancellation)).IsSuccess);
                Assert.True((await original.SendAsync(
                    new StartFactionWorkCommand(GameContent.TestLabFactionId),
                    Actor.Terminal,
                    TestCancellation)).IsSuccess);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }

        var expectedTarget = original.Current.Activity!.Target;
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        await service.SaveAsync(original, "target", TestCancellation);
        var json = await File.ReadAllTextAsync(
            Path.Combine(directory.Path, "target.json"),
            TestCancellation);
        var expectedKind = kind switch
        {
            "study" => "study",
            "crime" => "crime",
            "company" => "companyWork",
            "faction" => "factionWork",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        Assert.Contains($"\"kind\": \"{expectedKind}\"", json, StringComparison.Ordinal);

        var loadedGame = await service.LoadAsync("target", TestCancellation);
        try
        {
            var loaded = (GameRuntime)loadedGame;
            Assert.Equal(expectedTarget, loaded.Current.Activity!.Target);
            var loadedSnapshot = await loaded.QueryAsync(new GetSaveSnapshotQuery(), TestCancellation);
            Assert.Equal(expectedTarget, loadedSnapshot.Activity!.Target);
        }
        finally
        {
            (loadedGame as IDisposable)?.Dispose();
        }
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_WithUnknownActivityTargetKind_ThrowsJsonException()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var original = CreateRuntime(time);
        Assert.True((await original.SendAsync(
            new EarnMoneyCommand(100m),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        Assert.True((await original.SendAsync(
            new StartStudyCommand("algorithms"),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        await service.SaveAsync(original, "valid", TestCancellation);
        var json = await File.ReadAllTextAsync(
            Path.Combine(directory.Path, "valid.json"),
            TestCancellation);
        var invalid = json.Replace("\"kind\": \"study\"", "\"kind\": \"bogus\"", StringComparison.Ordinal);
        Assert.NotEqual(json, invalid);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "bad-target-kind.json"), invalid, TestCancellation);

        await Assert.ThrowsAsync<JsonException>(() => service.LoadAsync("bad-target-kind", TestCancellation));
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_WithUnknownActivityTargetProperty_ThrowsJsonException()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var original = CreateRuntime(time);
        Assert.True((await original.SendAsync(
            new EarnMoneyCommand(100m),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        Assert.True((await original.SendAsync(
            new StartStudyCommand("algorithms"),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        await service.SaveAsync(original, "valid", TestCancellation);
        var json = await File.ReadAllTextAsync(
            Path.Combine(directory.Path, "valid.json"),
            TestCancellation);
        var invalid = json.Replace(
            "\"facilityId\": \"rothman-university\"",
            "\"facilityId\": \"rothman-university\", \"crimeId\": \"mug\"",
            StringComparison.Ordinal);
        Assert.NotEqual(json, invalid);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "bad-target-shape.json"), invalid, TestCancellation);

        await Assert.ThrowsAsync<JsonException>(() => service.LoadAsync("bad-target-shape", TestCancellation));
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_WithMissingActivityTargetProperty_ThrowsJsonException()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var original = CreateRuntime(time);
        Assert.True((await original.SendAsync(
            new EarnMoneyCommand(100m),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        Assert.True((await original.SendAsync(
            new StartStudyCommand("algorithms"),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        await service.SaveAsync(original, "valid", TestCancellation);
        var json = await File.ReadAllTextAsync(
            Path.Combine(directory.Path, "valid.json"),
            TestCancellation);
        var invalid = json.Replace("\"courseId\": \"algorithms\",", string.Empty, StringComparison.Ordinal);
        Assert.NotEqual(json, invalid);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "missing-target-property.json"), invalid, TestCancellation);

        await Assert.ThrowsAsync<JsonException>(() => service.LoadAsync("missing-target-property", TestCancellation));
    }

    [Fact]
    public async Task SaveGameService_SaveAsync_OverwritesSlotAndLeavesNoTemporaryFiles()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var game = CreateRuntime(time);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        await game.SendAsync(new EarnMoneyCommand(10m), Actor.Terminal, TestCancellation);
        await service.SaveAsync(game, "slot", TestCancellation);
        await game.SendAsync(new EarnMoneyCommand(5m), Actor.Terminal, TestCancellation);
        await service.SaveAsync(game, "slot", TestCancellation);

        var files = Directory.GetFiles(directory.Path).Select(Path.GetFileName).ToArray();
        Assert.Equal(["slot.json"], files);
        var loaded = await service.LoadAsync("slot", TestCancellation);
        try
        {
            Assert.Equal(15m, ((GameRuntime)loaded).Current.Player.Money);
        }
        finally
        {
            (loaded as IDisposable)?.Dispose();
        }
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_WithMissingSlot_ThrowsFileNotFoundException()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        var exception = await Assert.ThrowsAsync<FileNotFoundException>(
            () => service.LoadAsync("missing", TestCancellation));

        Assert.Contains("missing", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_WithMalformedJson_ThrowsJsonException()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "bad.json"),
            "not json",
            TestCancellation);
        var time = new FakeTimeProvider();
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        await Assert.ThrowsAsync<JsonException>(() => service.LoadAsync("bad", TestCancellation));
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_WithUnsupportedVersion_ThrowsNotSupportedException()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "old.json"),
            """{"version":1}""",
            TestCancellation);
        var time = new FakeTimeProvider();
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        var exception = await Assert.ThrowsAsync<NotSupportedException>(
            () => service.LoadAsync("old", TestCancellation));

        Assert.Contains("1", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_WithVersionEleven_ThrowsNotSupportedException()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "v11.json"),
            """{"version":11}""",
            TestCancellation);
        var time = new FakeTimeProvider();
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        var exception = await Assert.ThrowsAsync<NotSupportedException>(
            () => service.LoadAsync("v11", TestCancellation));

        Assert.Contains("11", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_WithVersionEight_ThrowsNotSupportedException()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "v8.json"),
            """{"version":8}""",
            TestCancellation);
        var time = new FakeTimeProvider();
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        var exception = await Assert.ThrowsAsync<NotSupportedException>(
            () => service.LoadAsync("v8", TestCancellation));

        Assert.Contains("8", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_WithMissingVersion_ThrowsNotSupportedException()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "noversion.json"),
            "{}",
            TestCancellation);
        var time = new FakeTimeProvider();
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        var exception = await Assert.ThrowsAsync<NotSupportedException>(
            () => service.LoadAsync("noversion", TestCancellation));

        Assert.Contains("0", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_WithVersionThirteen_ThrowsNotSupportedException()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "v13.json"),
            """{"version":13}""",
            TestCancellation);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(new FakeTimeProvider(), snapshot));

        var exception = await Assert.ThrowsAsync<NotSupportedException>(
            () => service.LoadAsync("v13", TestCancellation));

        Assert.Contains("13", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveGameService_ConcurrentSaveAndNewGameAndReplace_AreSerialized()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var runtime = CreateRuntime(time);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        await service.SaveAsync(runtime, "slot", TestCancellation);
        var queryStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseQuery = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocking = new BlockingGame(runtime, queryStarted, releaseQuery);
        var saveTask = service.SaveAsync(blocking, SaveGameService.AutosaveSlot, TestCancellation);
        await queryStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        var created = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var beforeReplaceCalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IGame? replacement = null;
        var newGameTask = service.NewGameAndReplaceAsync(
            ProgressionMode.Tutorial,
            mode =>
            {
                created.TrySetResult();
                return new GameRuntime(
                    TestSetup.Starter with { RandomSeed = 0, Mode = mode },
                    LoopOptions,
                    time,
                    TaskPoolScheduler.Default);
            },
            _ =>
            {
                beforeReplaceCalled.TrySetResult();
                return Task.CompletedTask;
            },
            game => replacement = game,
            TestCancellation);
        await Task.Yield();

        Assert.False(created.Task.IsCompleted);
        Assert.False(beforeReplaceCalled.Task.IsCompleted);
        Assert.False(newGameTask.IsCompleted);

        releaseQuery.TrySetResult();
        await saveTask.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        await newGameTask.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);

        Assert.True(created.Task.IsCompleted);
        Assert.True(beforeReplaceCalled.Task.IsCompleted);
        Assert.NotNull(replacement);
        Assert.Equal(ProgressionMode.Tutorial, replacement!.Current.Mode);
        (replacement as IDisposable)?.Dispose();
    }

    [Fact]
    public async Task SaveGameService_ListSlotsAsync_WithMissingDirectory_ReturnsEmpty()
    {
        using var directory = new TemporaryDirectory();
        var missing = Path.Combine(directory.Path, "missing");
        var service = new SaveGameService(missing, snapshot => CreateRestoredRuntime(new FakeTimeProvider(), snapshot));

        var slots = await service.ListSlotsAsync(TestCancellation);

        Assert.Empty(slots);
    }

    [Fact]
    public async Task SaveGameService_ListSlotsAsync_ReturnsOnlyExistingValidSlotFiles()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "slot-2.json"), "{}", TestCancellation);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "slot-1.json"), "{}", TestCancellation);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "bad!.json"), "{}", TestCancellation);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, ".slot-1.guid.tmp"), "{}", TestCancellation);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "slot.json.tmp"), "{}", TestCancellation);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "notes.txt"), "{}", TestCancellation);
        Directory.CreateDirectory(Path.Combine(directory.Path, "folder.json"));
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(new FakeTimeProvider(), snapshot));

        var slots = await service.ListSlotsAsync(TestCancellation);

        Assert.Equal(["slot-1", "slot-2"], slots);
    }

    [Fact]
    public void SaveGameService_IsReservedSlotName_MatchesAutosaveCaseInsensitively()
    {
        Assert.True(SaveGameService.IsReservedSlotName("autosave"));
        Assert.True(SaveGameService.IsReservedSlotName("AutoSave"));
        Assert.False(SaveGameService.IsReservedSlotName("default"));
    }

    [Fact]
    public async Task SaveGameService_ConcurrentSaveAndLoadAndReplace_AreSerialized()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var runtime = CreateRuntime(time);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        await service.SaveAsync(runtime, "slot", TestCancellation);
        var queryStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseQuery = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocking = new BlockingGame(runtime, queryStarted, releaseQuery);

        var saveTask = service.SaveAsync(blocking, SaveGameService.AutosaveSlot, TestCancellation);
        await queryStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        var beforeReplaceCalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IGame? replacement = null;
        var loadTask = service.LoadAndReplaceAsync(
            "slot",
            _ =>
            {
                beforeReplaceCalled.TrySetResult();
                return Task.CompletedTask;
            },
            game => replacement = game,
            TestCancellation);
        await Task.Yield();

        Assert.False(beforeReplaceCalled.Task.IsCompleted);
        Assert.False(loadTask.IsCompleted);

        releaseQuery.TrySetResult();
        await saveTask.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        await loadTask.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);

        Assert.True(beforeReplaceCalled.Task.IsCompleted);
        Assert.NotNull(replacement);
        (replacement as IDisposable)?.Dispose();
    }

    [Fact]
    public async Task SaveGameService_InvalidSlotName_IsRejectedWithoutIo()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var game = CreateRuntime(time);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        Assert.False(SaveGameService.IsValidSlotName("../escape"));
        Assert.False(SaveGameService.IsValidSlotName(new string('a', 33)));
        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveAsync(game, "../escape", TestCancellation));
        await Assert.ThrowsAsync<ArgumentException>(
            () => service.LoadAsync("", TestCancellation));
        Assert.Empty(Directory.GetFileSystemEntries(directory.Path));
    }

    private static string[] PropertyNames(JsonElement element) =>
        element.EnumerateObject().Select(property => property.Name).ToArray();

    private static GameRuntime CreateRuntime(FakeTimeProvider time) => new(
        TestSetup.Starter with { RandomSeed = 0, Mode = ProgressionMode.Freeplay },
        LoopOptions,
        time,
        TaskPoolScheduler.Default);

    private static GameRuntime CreateRestoredRuntime(FakeTimeProvider time, GameSnapshot snapshot) => new(
        TestSetup.Starter with { RandomSeed = 0, Mode = ProgressionMode.Freeplay },
        LoopOptions,
        snapshot,
        time,
        TaskPoolScheduler.Default);

    private sealed class BlockingGame(
        IGame inner,
        TaskCompletionSource queryStarted,
        TaskCompletionSource releaseQuery) : IGame
    {
        public GameView Current => inner.Current;

        public IObservable<GameView> Views => inner.Views;

        public IObservable<GameEvent> Events => inner.Events;

        public GameClock Clock => inner.Clock;

        public Task<CommandResult<TResult>> SendAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default) =>
            inner.SendAsync(command, actor, cancellationToken);

        public async Task<TResult> QueryAsync<TResult>(
            IQuery<TResult> query,
            CancellationToken cancellationToken = default)
        {
            if (query is GetSaveSnapshotQuery)
            {
                queryStarted.TrySetResult();
                await releaseQuery.Task.WaitAsync(cancellationToken);
            }

            return await inner.QueryAsync(query, cancellationToken);
        }
    }

    private static void AssertSnapshotsEqual(GameSnapshot expected, GameSnapshot actual)
    {
        Assert.Equal(expected.Version, actual.Version);
        Assert.Equal(expected.Clock, actual.Clock);
        Assert.Equal(expected.RandomState, actual.RandomState);
        Assert.Equal(expected.Player.Money, actual.Player.Money);
        Assert.Equal(expected.Player.Skills.GetValueOrDefault("hacking"), actual.Player.Skills.GetValueOrDefault("hacking"));
        Assert.Equal(expected.Player.HomeServerId, actual.Player.HomeServerId);
        Assert.Equal(expected.Player.CurrentServerId, actual.Player.CurrentServerId);
        Assert.Equal(expected.Player.CurrentDirectory, actual.Player.CurrentDirectory);
        Assert.Equal(
            expected.Player.DiscoveredServers.ToArray(),
            actual.Player.DiscoveredServers.ToArray());
        Assert.Equal(expected.Servers.ToArray(), actual.Servers.ToArray());
        Assert.Equal(expected.Files.ToArray(), actual.Files.ToArray());
        Assert.Equal(expected.Directories.ToArray(), actual.Directories.ToArray());
        Assert.Equal(
            expected.Chronicle.PermanentCompletedRules.ToArray(),
            actual.Chronicle.PermanentCompletedRules.ToArray());
        Assert.Equal(
            expected.Chronicle.RunCompletedRules.ToArray(),
            actual.Chronicle.RunCompletedRules.ToArray());
        Assert.Equal(
            expected.Chronicle.PermanentUnlocks.ToArray(),
            actual.Chronicle.PermanentUnlocks.ToArray());
        Assert.Equal(
            expected.Chronicle.RunUnlocks.ToArray(),
            actual.Chronicle.RunUnlocks.ToArray());
        Assert.Equal(expected.Chronicle.NextEntryId, actual.Chronicle.NextEntryId);
        Assert.Equal(expected.Chronicle.Entries.ToArray(), actual.Chronicle.Entries.ToArray());
        Assert.Equal(expected.Activity, actual.Activity);
        Assert.Equal(expected.Programs.Owned.ToArray(), actual.Programs.Owned.ToArray());
    }
}
