using NullByte.Core.Domain;
using NullByte.Core.Persistence;
using NullByte.Shell.Persistence;

namespace NullByte.Shell.Tests.Infrastructure;

/// <summary>Entry points for tests that need a running game session or a save manager.</summary>
internal static class ShellTestSetup
{
    private const string LoopScript = "while (true) { await nb.Sleep(TimeSpan.FromSeconds(1)); }";

    public static SaveGameSerializer Serializer { get; } = new();

    /// <summary>A new game on the real clock that has been started. Dispose it when the test is done.</summary>
    public static async Task<GameSession> StartSessionAsync(
        RecordingOutput output,
        NarrativeProgressionMode narrativeMode = NarrativeProgressionMode.Tutorial)
    {
        var session = GameSession.Create(new GameSessionOptions { Output = output, NarrativeMode = narrativeMode });
        await session.StartAsync();

        return session;
    }

    public static SaveManager CreateSaveManager(ISaveStore store, TimeProvider? time = null)
        => new(store, Serializer, time);

    /// <summary>Plays a little: a script running with two threads on home, args and all.</summary>
    public static async Task<(GameSession Session, SaveGame Save, double UsedRam)> StartPlayedGameAsync(RecordingOutput output)
    {
        var session = await StartSessionAsync(output, NarrativeProgressionMode.Freeplay);

        var usedRam = await session.GameThread.InvokeAsync(async () =>
        {
            session.State.FileSystem.WriteFile("home", "loop.cx", LoopScript);
            var result = await session.Services.Scripts.Start("home", "loop.cx", ["alpha", "two words"], threads: 2);
            Assert.True(result.Succeeded, result.FailureMessage);
            return session.State.Network.GetServer("home").UsedRam;
        });

        Assert.True(usedRam > 0);

        var save = await session.CaptureSaveAsync(DateTimeOffset.UtcNow);
        return (session, save, usedRam);
    }

    /// <summary>What loading a save from disk does: write it out as JSON, read it back and rebuild the game from it.</summary>
    public static RestoredGame RoundTrip(SaveGame save)
        => SaveGameMapper.Restore(Serializer.Deserialize(Serializer.Serialize(save)));
}
