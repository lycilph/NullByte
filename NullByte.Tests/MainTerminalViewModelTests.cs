using NullByte.ViewModels;

namespace NullByte.Tests;

public sealed class MainTerminalViewModelTests
{
    [Fact]
    public void Initializes_with_terminal_welcome_output()
    {
        var viewModel = new MainTerminalViewModel();

        Assert.Equal("root@nullbyte:~$", viewModel.Prompt);
        Assert.Collection(
            viewModel.OutputLines,
            line => Assert.Equal(TerminalLineKind.Narrative, line.Kind),
            line => Assert.Equal(TerminalLineKind.System, line.Kind),
            line => Assert.Equal(string.Empty, line.Text),
            line => Assert.Contains("help", line.Text),
            line => Assert.Equal(string.Empty, line.Text),
            line => Assert.Equal(TerminalLineKind.Output, line.Kind));
    }
}
