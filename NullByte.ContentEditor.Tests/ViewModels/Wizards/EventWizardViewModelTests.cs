using NullByte.ContentEditor.ViewModels.Wizards;

namespace NullByte.ContentEditor.Tests.ViewModels.Wizards;

public sealed class EventWizardViewModelTests
{
    [Fact]
    public void MessageWithKnownPlaceholders_Preview_ResolvesPayloadValues()
    {
        var viewModel = new EventWizardViewModel
        {
            Message = "Access to {hostname}: {moneyTransferred}"
        };

        Assert.Equal("Access to tidelane-exchange: $625,000", viewModel.TerminalPreview);
        Assert.True(viewModel.HasValidPlaceholders);
        Assert.Empty(viewModel.UnknownPlaceholders);
    }

    [Fact]
    public void MessageWithUnknownPlaceholder_Validation_ReportsUnknownKey()
    {
        var viewModel = new EventWizardViewModel { Message = "Access to {host}" };

        Assert.False(viewModel.HasValidPlaceholders);
        Assert.Contains("host", viewModel.UnknownPlaceholders);
        Assert.Contains("host", viewModel.ValidationMessage);
    }

    [Fact]
    public void TriggerChanged_Payload_UpdatesAvailableFields()
    {
        var viewModel = new EventWizardViewModel\n        {\n            Trigger = "network.servers-discovered",\n            Message = "Discovered: {hostnames}"\n        };

        Assert.Equal("Available payload: hostnames", viewModel.AvailablePayload);
        Assert.Contains("n00dles, harbor, ledgerline", viewModel.TerminalPreview);
        Assert.False(viewModel.HasValidPlaceholders);
    }
}