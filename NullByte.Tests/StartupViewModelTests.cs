using NullByte.ViewModels.Startup;

namespace NullByte.Tests;

public sealed class StartupViewModelTests
{
    [Fact]
    public async Task RunAsync_SequenceCompletes_ReportsBootStepsInOrder()
    {
        var viewModel = new StartupViewModel();

        await viewModel.RunAsync(
            _ => Task.CompletedTask,
            () => 100);

        Assert.Collection(
            viewModel.CompletedMessages,
            message => Assert.Equal("booting rig           .......... [ OK ]", message),
            message => Assert.Equal("establishing tunnel    .......... [ OK ]", message),
            message => Assert.Equal("wiping fingerprints    .......... [ OK ]", message),
            message => Assert.Equal("loading contacts       .......... [ OK ]", message));
        Assert.Equal("[ OK ] SYSTEM READY", viewModel.CurrentStatus);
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

        var firstStepStatuses = observedStatuses.Take(10).ToArray();
        Assert.Equal(
            Enumerable.Range(0, 10)
                .Select(dotCount => $"booting rig           {new string('.', dotCount)}"),
            firstStepStatuses);

        Assert.Equal(
            Enumerable.Range(0, 4)
                .SelectMany(_ => delays)
                .Select(TimeSpan.FromMilliseconds),
            observedDelays.Take(40));
    }
}
