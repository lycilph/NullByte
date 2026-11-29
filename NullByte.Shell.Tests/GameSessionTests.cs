using NullByte.Core.Domain;
using NullByte.Shell.Tests.Infrastructure;

namespace NullByte.Shell.Tests;

/// <summary>Creating, starting and stopping a game session. Saving and loading have their own tests.</summary>
public sealed class GameSessionTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task StartAsync_StartsTheGameLoop()
    {
        await using var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput());

        Assert.True(session.GameThread.IsRunning);
    }

    [Fact]
    public async Task StartAsync_CalledTwice_ReportsTheFailureInsteadOfThrowing()
    {
        var output = new RecordingOutput();
        await using var session = await ShellTestSetup.StartSessionAsync(output);

        await session.StartAsync();

        Assert.Contains(output.Lines, line => line.StartsWith("Game loop failed to start with error:", StringComparison.Ordinal));
        Assert.True(session.GameThread.IsRunning);
    }

    [Fact]
    public async Task StopAsync_StopsTheGameLoop()
    {
        await using var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput());

        await session.StopAsync();

        Assert.False(session.GameThread.IsRunning);
    }

    [Fact]
    public async Task StopAsync_StopsTheScriptsThatAreRunning()
    {
        var output = new RecordingOutput();
        var (session, _, _) = await ShellTestSetup.StartPlayedGameAsync(output);
        await using var keepAlive = session;

        Assert.True(session.Services.Scripts.HasRunningProcesses);

        await session.StopAsync();

        Assert.False(session.Services.Scripts.HasRunningProcesses);
    }

    [Fact]
    public async Task DisposeAsync_CalledTwice_DoesNotThrow()
    {
        var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput());

        await session.DisposeAsync();

        var exception = await Record.ExceptionAsync(async () => await session.DisposeAsync());

        Assert.Null(exception);
    }

    [Fact]
    public async Task CaptureSaveAsync_RecordsTheSaveTimeAndTheCurrentSaveVersion()
    {
        await using var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput());
        var savedAt = new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.Zero);

        var save = await session.CaptureSaveAsync(savedAt);

        Assert.Equal(savedAt, save.SavedAtUtc);
        Assert.Equal(NullByte.Core.Persistence.SaveGame.CurrentVersion, save.Version);
    }

    [Fact]
    public async Task Create_WithoutANarrativeMode_StartsTheTutorial()
    {
        await using var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput());

        Assert.Equal(NarrativeProgressionMode.Tutorial, session.State.Narrative.Mode);
    }

    [Fact]
    public async Task Create_WithFreeplay_SkipsTheTutorial()
    {
        await using var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput(), NarrativeProgressionMode.Freeplay);

        Assert.Equal(NarrativeProgressionMode.Freeplay, session.State.Narrative.Mode);
    }

    [Fact]
    public async Task AScriptThatFails_IsReportedOnTheOutput()
    {
        var output = new RecordingOutput();
        await using var session = await ShellTestSetup.StartSessionAsync(output, NarrativeProgressionMode.Freeplay);

        await session.GameThread.InvokeAsync(async () =>
        {
            session.State.FileSystem.WriteFile("home", "boom.cx", "throw new InvalidOperationException(\"boom\");");

            var result = await session.Services.Scripts.Start("home", "boom.cx", []);

            Assert.True(result.Succeeded, result.FailureMessage);
        });

        await output.WaitForLineAsync("Process 1 failed: boom", Timeout);
    }
}
