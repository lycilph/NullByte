using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NullByte.Shell.Persistence;
using NullByte.Shell.Tests.Infrastructure;

namespace NullByte.Shell.Tests.Persistence;

/// <summary>
/// Autosave on a fake clock: a tick happens exactly when the test moves time forward, so nothing here sleeps.
/// </summary>
public sealed class AutosaveServiceTests
{
    private const string Saved = "Game autosaved.";

    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Autosave_WhenTheIntervalHasPassed_WritesTheAutosaveSlot()
    {
        var output = new RecordingOutput();
        var store = Substitute.For<ISaveStore>();
        var time = new FakeTimeProvider();
        await using var session = await ShellTestSetup.StartSessionAsync(output);

        await using (new AutosaveService(ShellTestSetup.CreateSaveManager(store), session, output, Interval, time))
        {
            time.Advance(Interval);
            await output.WaitForLineAsync(Saved, Timeout);
        }

        await store.Received(1).WriteAsync(AutosaveService.Slot, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Autosave_WhenTheIntervalHasNotPassed_WritesNothing()
    {
        var output = new RecordingOutput();
        var store = Substitute.For<ISaveStore>();
        var time = new FakeTimeProvider();
        await using var session = await ShellTestSetup.StartSessionAsync(output);

        await using (new AutosaveService(ShellTestSetup.CreateSaveManager(store), session, output, Interval, time))
        {
            time.Advance(Interval - TimeSpan.FromSeconds(1));
        }

        await store.DidNotReceive().WriteAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        Assert.DoesNotContain(Saved, output.Lines);
    }

    [Fact]
    public async Task Autosave_AfterEveryInterval_WritesAgain()
    {
        var output = new RecordingOutput();
        var store = Substitute.For<ISaveStore>();
        var time = new FakeTimeProvider();
        await using var session = await ShellTestSetup.StartSessionAsync(output);

        await using (new AutosaveService(ShellTestSetup.CreateSaveManager(store), session, output, Interval, time))
        {
            time.Advance(Interval);
            await output.WaitForLineAsync(Saved, Timeout, count: 1);

            time.Advance(Interval);
            await output.WaitForLineAsync(Saved, Timeout, count: 2);
        }

        await store.Received(2).WriteAsync(AutosaveService.Slot, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Autosave_WhenTheStoreFails_ReportsItAndKeepsRunning()
    {
        var output = new RecordingOutput();
        var store = Substitute.For<ISaveStore>();
        store
            .WriteAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("disk full")));
        var time = new FakeTimeProvider();
        await using var session = await ShellTestSetup.StartSessionAsync(output);

        await using (new AutosaveService(ShellTestSetup.CreateSaveManager(store), session, output, Interval, time))
        {
            time.Advance(Interval);
            await output.WaitForLineAsync("Autosave failed: disk full", Timeout, count: 1);

            time.Advance(Interval);
            await output.WaitForLineAsync("Autosave failed: disk full", Timeout, count: 2);
        }

        Assert.DoesNotContain(Saved, output.Lines);
    }

    [Fact]
    public async Task Constructor_WithAnIntervalThatIsNotPositive_Throws()
    {
        var output = new RecordingOutput();
        await using var session = await ShellTestSetup.StartSessionAsync(output);
        var saves = ShellTestSetup.CreateSaveManager(Substitute.For<ISaveStore>());

        Assert.Throws<ArgumentOutOfRangeException>(() => new AutosaveService(saves, session, output, TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AutosaveService(saves, session, output, TimeSpan.FromSeconds(-1)));
    }

    [Fact]
    public async Task Constructor_WithNullArguments_Throws()
    {
        var output = new RecordingOutput();
        await using var session = await ShellTestSetup.StartSessionAsync(output);
        var saves = ShellTestSetup.CreateSaveManager(Substitute.For<ISaveStore>());

        Assert.Throws<ArgumentNullException>(() => new AutosaveService(null!, session, output, Interval));
        Assert.Throws<ArgumentNullException>(() => new AutosaveService(saves, null!, output, Interval));
        Assert.Throws<ArgumentNullException>(() => new AutosaveService(saves, session, null!, Interval));
    }
}
