using NullByte.ContentEditor.ViewModels.Publish;

namespace NullByte.ContentEditor.Tests.ViewModels.Publish;

public sealed class PublishViewModelTests
{
    [Fact]
    public void InitialState_PublishGate_IsBlocked()
    {
        var viewModel = new PublishViewModel();

        Assert.False(viewModel.CanSimulatePublish);
        Assert.False(viewModel.SimulatePublishCommand.CanExecute(null));
        Assert.Equal("BLOCKED · 1 error and 2 unacknowledged warnings", viewModel.GateStatus);
        Assert.Equal("Danger", viewModel.GateSeverity);
    }

    [Fact]
    public void AcknowledgementsAndResolvedError_PublishGateBecomesReady()
    {
        var viewModel = new PublishViewModel();

        viewModel.FixFault = true;
        Assert.Equal("Warning", viewModel.GateSeverity);
        Assert.False(viewModel.SimulatePublishCommand.CanExecute(null));

        viewModel.AcknowledgeCapability = true;
        Assert.False(viewModel.SimulatePublishCommand.CanExecute(null));

        viewModel.AcknowledgeEmptyGrants = true;

        Assert.True(viewModel.CanSimulatePublish);
        Assert.True(viewModel.SimulatePublishCommand.CanExecute(null));
        Assert.Equal("READY · all errors resolved and warnings acknowledged", viewModel.GateStatus);
        Assert.Equal("Ready", viewModel.GateSeverity);
    }

    [Fact]
    public void SimulatePublishCommand_WhenGateIsReady_ReportsSimulationWithoutWritingFiles()
    {
        var viewModel = new PublishViewModel
        {
            FixFault = true,
            AcknowledgeCapability = true,
            AcknowledgeEmptyGrants = true
        };

        viewModel.SimulatePublishCommand.Execute(null);

        Assert.True(viewModel.SimulationCompleted);
        Assert.Contains("Simulation complete", viewModel.SimulationResult);
        Assert.Contains("No files were written", viewModel.SimulationResult);
    }

    [Fact]
    public void GateBecomesBlockedAfterSimulation_WhenErrorIsReintroduced()
    {
        var viewModel = new PublishViewModel
        {
            FixFault = true,
            AcknowledgeCapability = true,
            AcknowledgeEmptyGrants = true
        };
        viewModel.SimulatePublishCommand.Execute(null);

        viewModel.FixFault = false;

        Assert.False(viewModel.SimulatePublishCommand.CanExecute(null));
        Assert.False(viewModel.SimulationCompleted);
        Assert.Equal("Danger", viewModel.GateSeverity);
        Assert.Equal("No files have been written. This page is a visual prototype.", viewModel.SimulationResult);
    }
}
