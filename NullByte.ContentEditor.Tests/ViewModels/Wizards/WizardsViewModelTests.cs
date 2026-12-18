using NullByte.ContentEditor.ViewModels.Wizards;

namespace NullByte.ContentEditor.Tests.ViewModels.Wizards;

public sealed class WizardsViewModelTests
{
    [Fact]
    public void OpenWizardCommand_SupportedWizard_SelectsWizard()
    {
        var viewModel = new WizardsViewModel();

        viewModel.OpenWizardCommand.Execute("Server");

        Assert.Equal("Server", viewModel.CurrentWizard);
    }

    [Fact]
    public void OpenWizardCommand_UnsupportedWizard_RejectsSelection()
    {
        var viewModel = new WizardsViewModel();

        Assert.Throws<ArgumentOutOfRangeException>(() => viewModel.OpenWizardCommand.Execute("Milestone"));
        Assert.Null(viewModel.CurrentWizard);
    }

    [Fact]
    public void ReturnToDirectoryCommand_SelectedWizard_ClearsSelection()
    {
        var viewModel = new WizardsViewModel();
        viewModel.OpenWizardCommand.Execute("Event");

        viewModel.ReturnToDirectoryCommand.Execute(null);

        Assert.Null(viewModel.CurrentWizard);
    }
}
