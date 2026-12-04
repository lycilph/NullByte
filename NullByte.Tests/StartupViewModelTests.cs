using NullByte.ViewModels.Startup;

namespace NullByte.Tests;

public sealed class StartupViewModelTests
{
    private const int MessageColumnWidth = 22;
    private const int DotCount = 10;

    private static readonly string[] StartupSteps =
    [
        "booting rig",
        "establishing tunnel",
        "wiping fingerprints",
        "loading contacts"
    ];

    [Fact]
    public async Task RunAsync_SequenceCompletes_ReportsBootStepsInOrder()
    {
        var viewModel = new StartupViewModel();

        await viewModel.RunAsync(
            _ => Task.CompletedTask,
            () => 100);

        Assert.Equal(
            StartupSteps.Select(step =>
                $"{step.PadRight(MessageColumnWidth)}{new string('.', DotCount)} [ OK ]"),
            viewModel.CompletedMessages);
        Assert.Equal("[ OK ] SYSTEM READY", viewModel.CurrentStatus);
        Assert.True(viewModel.IsSystemReady);
        Assert.True(viewModel.IsComplete);
    }

    [Fact]
    public async Task RunAsync_ShowsTextBeforeTenDots_AndUsesRandomizedDotDelays()
    {
        var viewModel = new StartupViewModel();
        var observedStatuses = new List<string>();
        var observedDelays = new List<TimeSpan>();
        var delays = new[] { 90, 137, 204 };
        var delayIndex = 0;

        await viewModel.RunAsync(
            delay =>
            {
                observedDelays.Add(delay);
                observedStatuses.Add(viewModel.CurrentStatus);
                return Task.CompletedTask;
            },
            () => delays[delayIndex++ % delays.Length]);

        Assert.Equal(
            Enumerable.Range(0, DotCount)
                .Select(dotCount =>
                    $"{StartupSteps[0].PadRight(MessageColumnWidth)}{new string('.', dotCount)}"),
            observedStatuses.Take(DotCount));

        Assert.Equal(
            Enumerable.Range(0, StartupSteps.Length)
                .SelectMany(_ => delays)
                .Select(TimeSpan.FromMilliseconds),
            observedDelays.Take(StartupSteps.Length * DotCount));
    }
}
