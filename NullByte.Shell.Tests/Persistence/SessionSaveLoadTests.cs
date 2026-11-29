using NullByte.Core.Persistence;
using NullByte.Core.Scripting;
using NullByte.Shell.Tests.Infrastructure;

namespace NullByte.Shell.Tests.Persistence;

/// <summary>Playing a little, saving, and starting a new session from the save.</summary>
public sealed class SessionSaveLoadTests
{
    [Fact]
    public async Task Load_RestartsARunningScriptWithTheSameThreadsArgumentsAndRam()
    {
        var output = new RecordingOutput();
        var (first, save, usedRam) = await ShellTestSetup.StartPlayedGameAsync(output);
        await using var keepAlive = first;

        Assert.Single(save.Processes);

        await using var second = GameSession.Create(new GameSessionOptions { Output = output }.WithSave(ShellTestSetup.RoundTrip(save)));
        await second.StartAsync();

        var running = await second.GameThread.InvokeAsync(() =>
            Task.FromResult(second.Services.Scripts.ProcessesRunning("home")));

        var restarted = Assert.Single(running);
        Assert.Equal("loop.cx", restarted.Filename);
        Assert.Equal(2, restarted.Threads);
        Assert.Equal(new[] { "alpha", "two words" }, restarted.Args);
        Assert.Equal(ScriptProcessState.Running, restarted.State);

        var usedRamAfter = await second.GameThread.InvokeAsync(() =>
            Task.FromResult(second.State.Network.GetServer("home").UsedRam));
        Assert.Equal(usedRam, usedRamAfter);
    }

    [Fact]
    public async Task Load_ContinuesTheClockFromTheSavedGameTime()
    {
        var output = new RecordingOutput();
        var (first, save, _) = await ShellTestSetup.StartPlayedGameAsync(output);
        await using var keepAlive = first;

        var later = save with { GameTime = TimeSpan.FromHours(3) };

        await using var second = GameSession.Create(new GameSessionOptions { Output = output }.WithSave(ShellTestSetup.RoundTrip(later)));
        await second.StartAsync();

        Assert.True(second.Clock.Elapsed >= TimeSpan.FromHours(3));
        Assert.True(second.Clock.Elapsed < TimeSpan.FromHours(3) + TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Load_ReportsAScriptThatCannotRestart_AndStillLoadsTheGame()
    {
        var output = new RecordingOutput();
        var (first, save, _) = await ShellTestSetup.StartPlayedGameAsync(output);
        await using var keepAlive = first;

        // The script file is gone from the save, so its process cannot start again.
        var withoutScript = save with { Files = save.Files.Where(file => file.Name != "loop.cx").ToArray() };

        await using var second = GameSession.Create(new GameSessionOptions { Output = output }.WithSave(ShellTestSetup.RoundTrip(withoutScript)));
        await second.StartAsync();

        Assert.Contains(output.Lines, line => line.Contains("Could not restart loop.cx") && line.Contains("File not found"));

        var running = await second.GameThread.InvokeAsync(() =>
            Task.FromResult(second.Services.Scripts.ProcessesRunning("home")));
        Assert.Empty(running);
        Assert.Equal(0.0, second.State.Network.GetServer("home").UsedRam);
    }

    [Fact]
    public async Task WithSave_CarriesOverTheStateTheGameTimeAndTheProcesses()
    {
        var output = new RecordingOutput();
        var (first, save, _) = await ShellTestSetup.StartPlayedGameAsync(output);
        await using var keepAlive = first;
        var restored = ShellTestSetup.RoundTrip(save with { GameTime = TimeSpan.FromHours(2) });

        var options = new GameSessionOptions { Output = output }.WithSave(restored);

        Assert.Same(restored.State, options.State);
        Assert.Equal(TimeSpan.FromHours(2), options.InitialGameTime);
        Assert.Same(restored.Processes, options.ProcessesToRestart);
    }

    [Fact]
    public void WithSave_WithoutARestoredGame_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new GameSessionOptions { Output = new RecordingOutput() }.WithSave(null!));
    }
}
