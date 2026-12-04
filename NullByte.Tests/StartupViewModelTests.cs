using NullByte.ViewModels.Startup;

namespace NullByte.Tests;

public sealed class StartupViewModelTests
{
    [Fact]
    public async Task RunAsync_SequenceCompletes_ReportsBootStepsInOrder()
    {
        var viewModel = new StartupViewModel();

        await viewModel.RunAsync(_ => Task.CompletedTask);

        Assert.Collection(
            viewModel.CompletedMessages,
            message => Assert.Equal("[ OK ] booting rig", message),
            message => Assert.Equal("[ OK ] establishing tunnel", message),
            message => Assert.Equal("[ OK ] wiping fingerprints", message),
            message => Assert.Equal("[ OK ] loading contacts", message));
        Assert.Equal("[ OK ] SYSTEM READY", viewModel.CurrentStatus);
        Assert.True(viewModel.IsComplete);
    }
}
