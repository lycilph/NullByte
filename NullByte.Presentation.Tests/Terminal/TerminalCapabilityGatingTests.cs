using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Runtime;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class TerminalCapabilityGatingTests
{
    private static readonly GameLoopOptions StepOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 32,
        MaxBatchSize = 32
    };

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FreshTutorial_HidesLockedCommandsAsUnknownUntilUnlocked()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions, mode: GameMode.Tutorial);

        Assert.NotNull(host.Catalog.FindAvailable("status"));
        Assert.NotNull(host.Catalog.FindAvailable("reset"));
        foreach (var locked in new[]
                 {
                     "help", "clear", "cls", "exit", "scan", "analyze", "connect", "home", "nuke", "programs", "openport",
                     "hack", "grow", "weaken", "backdoor", "study", "train", "company", "crime",
                     "ls", "cd", "pwd", "cat", "write", "mkdir", "rm", "run", "mem", "free", "ps", "kill", "killall", "journal", "guide",
                     "system", "factions", "augmentations", "install", "hardware", "botnet", "cloud",
                     "interface", "save", "load"
                 })
        {
            Assert.Null(host.Catalog.FindAvailable(locked));
            var result = await host.Terminal.ExecuteAsync(locked, TestCancellation);
            Assert.Equal(
                $"Unknown command '{locked}'. Type 'help' for available commands.",
                Assert.Single(result).Text);
        }
    }

    [Theory]
    [InlineData(UnlockIds.HostControls, "help")]
    [InlineData(UnlockIds.HostControls, "clear")]
    [InlineData(UnlockIds.HostControls, "cls")]
    [InlineData(UnlockIds.HostControls, "journal")]
    [InlineData(UnlockIds.HostControls, "guide")]
    [InlineData(UnlockIds.HostControls, "programs")]
    [InlineData(UnlockIds.NetworkScan, "scan")]
    [InlineData(UnlockIds.NetworkAnalyze, "analyze")]
    [InlineData(UnlockIds.NetworkConnect, "connect")]
    [InlineData(UnlockIds.NetworkConnect, "home")]
    [InlineData(UnlockIds.ServerOperations, "hack")]
    [InlineData(UnlockIds.ServerOperations, "grow")]
    [InlineData(UnlockIds.ServerOperations, "weaken")]
    [InlineData(UnlockIds.ServerBackdoor, "backdoor")]
    [InlineData(UnlockIds.FilesNavigation, "ls")]
    [InlineData(UnlockIds.FilesNavigation, "cd")]
    [InlineData(UnlockIds.FilesNavigation, "pwd")]
    [InlineData(UnlockIds.FilesRead, "cat")]
    [InlineData(UnlockIds.FilesManage, "write")]
    [InlineData(UnlockIds.FilesManage, "mkdir")]
    [InlineData(UnlockIds.FilesManage, "rm")]
    [InlineData(UnlockIds.ScriptsExecute, "run")]
    [InlineData(UnlockIds.ScriptsInspect, "mem")]
    [InlineData(UnlockIds.ScriptsInspect, "free")]
    [InlineData(UnlockIds.ScriptsInspect, "ps")]
    [InlineData(UnlockIds.ScriptsControl, "kill")]
    [InlineData(UnlockIds.ScriptsControl, "killall")]
    [InlineData(UnlockIds.ActivitiesLearn, "study")]
    [InlineData(UnlockIds.ActivitiesLearn, "train")]
    [InlineData(UnlockIds.ActivitiesWork, "company")]
    [InlineData(UnlockIds.ActivitiesCrime, "crime")]
    [InlineData(UnlockIds.ActivitiesManage, "activity")]
    [InlineData(UnlockIds.ActivitiesManage, "focus")]
    [InlineData(UnlockIds.ActivitiesManage, "stop")]
    [InlineData(UnlockIds.FactionsInspect, "factions")]
    [InlineData(UnlockIds.AugmentationsInspect, "augmentations")]
    [InlineData(UnlockIds.PrestigeInstall, "install")]
    [InlineData(UnlockIds.BotnetInspect, "botnet")]
    [InlineData(UnlockIds.CloudInspect, "cloud")]
    [InlineData(UnlockIds.SystemDialog, "system")]
    [InlineData(UnlockIds.ServerRootAccess, "openport")]
    public void UnlockingCapabilityMakesMappedTerminalCommandAvailable(string unlockId, string command)
    {
        using var host = TerminalTestHost.Create(
            loopOptions: StepOptions,
            mode: GameMode.Tutorial,
            initialUnlocks: [unlockId]);

        Assert.NotNull(host.Catalog.FindAvailable(command));
        Assert.Contains(command, host.Catalog.GetCompletionCommandNames());
    }

    [Fact]
    public void Nuke_RequiresBothRootAccessAndActionNuke()
    {
        using var rootOnly = TerminalTestHost.Create(
            loopOptions: StepOptions,
            mode: GameMode.Tutorial,
            initialUnlocks: [UnlockIds.ServerRootAccess]);
        using var nukeOnly = TerminalTestHost.Create(
            loopOptions: StepOptions,
            mode: GameMode.Tutorial,
            initialUnlocks: [UnlockIds.ActionNuke]);
        using var both = TerminalTestHost.Create(
            loopOptions: StepOptions,
            mode: GameMode.Tutorial,
            initialUnlocks: [UnlockIds.ServerRootAccess, UnlockIds.ActionNuke]);

        Assert.Null(rootOnly.Catalog.FindAvailable("nuke"));
        Assert.Null(nukeOnly.Catalog.FindAvailable("nuke"));
        Assert.NotNull(both.Catalog.FindAvailable("nuke"));
    }

    [Fact]
    public void HardwareAndInterface_UseRetainedHardwareRulesNotOldCapabilityGates()
    {
        using var hardwareHost = TerminalTestHost.Create(
            loopOptions: StepOptions,
            mode: GameMode.Tutorial,
            initialUnlocks: [UnlockIds.HardwareCommand]);

        Assert.NotNull(hardwareHost.Catalog.FindAvailable("hardware"));
        Assert.Null(hardwareHost.Catalog.FindAvailable("interface"));
        Assert.NotNull(hardwareHost.Catalog.FindAvailable("reset"));
    }
}
