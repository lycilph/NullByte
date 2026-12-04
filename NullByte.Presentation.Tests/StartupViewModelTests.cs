using NullByte.ViewModels.Startup;

namespace NullByte.Presentation.Tests;

public sealed class StartupViewModelTests
{
    private const int DotColumn = 42;

    private static readonly string[] StartupSteps =
    [
        "booting rig ",
        "establishing tunnel ",
        "Memory map verified ",
        "Runtime environment linked ",
        "Network interface initialized ",
        "Security subsystem loaded ",
        "Command interpreter standing by ",
        "Terminal session prepared "
    ];

    [Fact]
    public async Task RunAsync_SequenceCompletes_ReportsBootStepsInOrder_WithAlignedOkMarkers()
    {
        var viewModel = new StartupViewModel();

        await viewModel.RunAsync(
            _ => Task.CompletedTask,
            () => 100);

        var expectedMessages = StartupSteps.Select(step =>
            $"{step}{new string('.', DotColumn - step.Length)} [ OK ]");

        Assert.Equal(expectedMessages, viewModel.CompletedMessages.Take(StartupSteps.Length));
        Assert.Single(viewModel.CompletedMessages.Skip(StartupSteps.Length));
        Assert.All(
            viewModel.CompletedMessages.Take(StartupSteps.Length),
            message => Assert.Equal(DotColumn, message.IndexOf(" [ OK ]", StringComparison.Ordinal)));
        Assert.Equal("SYSTEM READY", viewModel.CurrentStatus);
        Assert.True(viewModel.IsSystemReady);
        Assert.True(viewModel.IsComplete);
    }

    [Fact]
    public async Task RunAsync_ShowsTextBeforeVariableDots_AndUsesRandomizedDotDelays()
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

        var firstStepDotCount = DotColumn - StartupSteps[0].Length;
        var expectedFirstStepStatuses = Enumerable.Range(0, firstStepDotCount)
            .Select(dotCount => $"{StartupSteps[0]}{new string('.', dotCount)}");

        Assert.Equal(expectedFirstStepStatuses, observedStatuses.Take(firstStepDotCount));

        var totalDotCount = StartupSteps.Sum(step => DotColumn - step.Length);
        Assert.Equal(
            Enumerable.Range(0, totalDotCount)
                .Select(index => TimeSpan.FromMilliseconds(delays[index % delays.Length])),
            observedDelays.Take(totalDotCount));
    }
}
