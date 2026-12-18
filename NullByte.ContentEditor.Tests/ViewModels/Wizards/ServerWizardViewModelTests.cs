using NullByte.ContentEditor.ViewModels.Wizards;

namespace NullByte.ContentEditor.Tests.ViewModels.Wizards;

public sealed class ServerWizardViewModelTests
{
    [Fact]
    public void NextStepCommand_FirstStep_AdvancesAndUpdatesNavigationState()
    {
        var viewModel = new ServerWizardViewModel();

        viewModel.NextStepCommand.Execute(null);

        Assert.Equal(1, viewModel.CurrentStep);
        Assert.True(viewModel.CanGoPrevious);
        Assert.True(viewModel.CanGoNext);
        Assert.Equal("Step 2 of 5 · Identity", viewModel.StepStatus);
    }

    [Fact]
    public void GoToStepCommand_OutOfRangeStep_ClampsToLastStep()
    {
        var viewModel = new ServerWizardViewModel();

        viewModel.GoToStepCommand.Execute(99);

        Assert.Equal(4, viewModel.CurrentStep);
        Assert.False(viewModel.CanGoNext);
    }

    [Fact]
    public void HostnameChanged_PreviewProperties_ReflectCurrentDraft()
    {
        var viewModel = new ServerWizardViewModel { Hostname = "new-node" };

        Assert.Equal("new-node", viewModel.PreviewHostname);
        Assert.Contains("harbor  ─────▶  new-node", viewModel.PreviewConnection);
        Assert.Contains("hostname       new-node", viewModel.ReviewSummary);
    }
}