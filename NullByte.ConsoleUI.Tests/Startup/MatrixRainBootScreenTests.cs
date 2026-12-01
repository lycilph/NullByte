using NullByte.ConsoleUI.Startup;
using NullByte.ConsoleUI.Tests.Infrastructure;

namespace NullByte.ConsoleUI.Tests.Startup;

public sealed class MatrixRainBootScreenTests
{
    [Fact]
    public async Task BootSequence_renders_its_text_over_the_rain_background()
    {
        var console = new FakeTerminalConsole { Width = 80, Height = 24 };
        using var screen = new MatrixRainBootScreen(console);

        await new BootSequence(
            screen,
            (_, _) => Task.CompletedTask,
            new Random(42)).RunAsync(TestContext.Current.CancellationToken);

        Assert.Contains(Enumerable.Range(0, console.Height), row =>
            console.Row(row).Contains("NULLBYTE") && console.Row(row).Contains("SYSTEMS"));
        Assert.Contains(Enumerable.Range(0, console.Height), row =>
            console.Row(row).Contains("SYSTEM") && console.Row(row).Contains("READY"));
        Assert.Contains(Enumerable.Range(0, console.Height), row =>
            console.BackgroundRow(row).Any(character => character != ' '));

        screen.Dispose();
        Assert.True(console.Restored);
    }
    [Fact]
    public void Flush_renders_at_most_once_per_refresh_interval()
    {
        var console = new FakeTerminalConsole { Width = 80, Height = 24 };
        using var screen = new MatrixRainBootScreen(console);

        screen.Flush();
        for (var index = 0; index < 20; index++)
            screen.Flush();

        Assert.Equal(console.Height, console.RowsWritten);
    }

}
