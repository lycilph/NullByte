using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class BotnetNodeViewModelTests
{
    [Fact]
    public void Update_UsesStableConfigurationForLimitsLabelsAndDescriptions()
    {
        var viewModel = new BotnetNodeViewModel();
        var configuration = new BotnetConfigurationView(
            250,
            128,
            32,
            "Increase level",
            "Expand memory",
            "Add processor",
            "Raises the production level.",
            "Doubles installed memory.",
            "Adds one processing core.");

        viewModel.Update(
            new GameBotnetNodeView(
                0,
                3,
                4,
                2,
                1.5,
                100m,
                200m,
                300m),
            250m,
            configuration);

        Assert.Equal("Level 3 / 250", viewModel.LevelDisplay);
        Assert.Equal("RAM 4 GB / 128 GB", viewModel.RamDisplay);
        Assert.Equal("Cores 2 / 32", viewModel.CoresDisplay);
        Assert.Equal("Increase level — $100", viewModel.LevelUpgradeLabel);
        Assert.Equal("Expand memory — $200", viewModel.RamUpgradeLabel);
        Assert.Equal("Add processor — $300", viewModel.CoresUpgradeLabel);
        Assert.Equal("Raises the production level.", viewModel.LevelUpgradeDescription);
        Assert.Equal("Doubles installed memory.", viewModel.RamUpgradeDescription);
        Assert.Equal("Adds one processing core.", viewModel.CoresUpgradeDescription);
        Assert.True(viewModel.CanUpgradeLevel);
        Assert.True(viewModel.CanUpgradeRam);
        Assert.False(viewModel.CanUpgradeCores);
    }
}
