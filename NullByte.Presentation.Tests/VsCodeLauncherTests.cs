using NullByte.Presentation.Services;

namespace NullByte.Presentation.Tests;

public sealed class VsCodeLauncherTests
{
    [Fact]
    public void BuildArguments_WhenOpeningWorkspace_UsesGameInitiatedLaunchUri()
    {
        var arguments = VsCodeLauncher.BuildArguments();

        Assert.Contains("--open-url", arguments);
        Assert.Contains("vscode://nullbyte.nullbyte-vscode/launch", arguments);
        Assert.DoesNotContain("--folder-uri", arguments);
        Assert.DoesNotContain("-n", arguments);
    }
}
