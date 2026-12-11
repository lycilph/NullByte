using NullByte.Core.GameRuntime.Queries;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class CloudServerItemViewModelTests
{
    [Fact]
    public void Update_WithNextTierAndEnoughMoney_EnablesUpgradeAndShowsLegacyLabel()
    {
        var viewModel = new CloudServerItemViewModel();
        var id = Guid.NewGuid();

        viewModel.Update(new CloudServerView(id, "cloud-one", 8, 16, 50_000m), playerMoney: 60_000m);

        Assert.Equal(id, viewModel.Id);
        Assert.Equal("cloud-one", viewModel.Hostname);
        Assert.Equal("RAM 8 GB", viewModel.RamDisplay);
        Assert.StartsWith("Upgrade to 16 GB — $", viewModel.UpgradeLabel);
        Assert.True(viewModel.CanUpgrade);
        Assert.False(viewModel.CanRename);
    }

    [Fact]
    public void Update_AtMaximumTierOrWithoutFunds_DisablesUpgrade()
    {
        var viewModel = new CloudServerItemViewModel();
        viewModel.Update(new CloudServerView(Guid.NewGuid(), "cloud-one", 256, null, null), playerMoney: 10_000_000m);

        Assert.Equal("Max RAM", viewModel.UpgradeLabel);
        Assert.False(viewModel.CanUpgrade);

        viewModel.Update(new CloudServerView(Guid.NewGuid(), "cloud-two", 8, 16, 50_000m), playerMoney: 100m);

        Assert.False(viewModel.CanUpgrade);
    }

    [Fact]
    public void NewHostname_DifferentFromHostname_EnablesRename()
    {
        var viewModel = new CloudServerItemViewModel();
        viewModel.Update(new CloudServerView(Guid.NewGuid(), "cloud-one", 8, 16, 50_000m), playerMoney: 0m);

        viewModel.NewHostname = "cloud-renamed";

        Assert.True(viewModel.CanRename);
    }
}
