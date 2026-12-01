using NSubstitute;
using NullByte.ConsoleUI.Terminal;
using NullByte.ConsoleUI.Terminal.TabCompletion;
using NullByte.ConsoleUI.Tests.Infrastructure;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class ThreadSafeConsoleTerminalTests
{
    private readonly FakeTerminalConsole console = new() { Width = 40, Height = 6 };
    private readonly ThreadSafeConsoleTerminal terminal;
    private const int InputRow = 5;

    public ThreadSafeConsoleTerminalTests() => terminal = new ThreadSafeConsoleTerminal(console, prompt: "> ");

    private static async Task<List<string>> ReadCommandsAsync(ThreadSafeConsoleTerminal terminal)
    {
        var commands = new List<string>();
        await foreach (var command in terminal.ReadCommandsAsync()) commands.Add(command);
        return commands;
    }

    [Fact]
    public void ProcessFrame_DrawsOutputAboveTheInputLine()
    {
        terminal.WriteLine("hello");
        terminal.ProcessFrame();
        Assert.Equal("hello", console.Row(4));
        Assert.Equal(">", console.Row(InputRow));
        Assert.Equal(string.Empty, console.Row(3));
    }

    [Fact]
    public void ProcessFrame_WithNothingNew_DoesNotRedraw()
    {
        terminal.ProcessFrame();
        var drawn = console.RowsWritten;
        terminal.ProcessFrame();
        Assert.Equal(drawn, console.RowsWritten);
    }

    [Fact]
    public void AMultiLineMessage_BecomesOneLinePerRow()
    {
        terminal.WriteLine("first\nsecond");
        terminal.ProcessFrame();
        Assert.Equal("first", console.Row(3));
        Assert.Equal("second", console.Row(4));
    }

    [Fact]
    public async Task ATypedCommand_IsEchoedAndQueuedForTheGame()
    {
        console.Type("scan");
        console.Press(ConsoleKey.Enter);
        terminal.ProcessFrame();
        await terminal.DisposeAsync();
        Assert.Equal("> scan", console.Row(4));
        Assert.Equal(["scan"], await ReadCommandsAsync(terminal));
    }

    [Fact]
    public void WhileInputIsDisabled_TypedKeysAreNotEdited()
    {
        terminal.SetInputEnabled(false);
        console.Type("abc");
        terminal.ProcessFrame();
        Assert.Equal(">", console.Row(InputRow));
    }

    [Fact]
    public void ThePromptCanBeChanged()
    {
        terminal.SetPrompt("root $ ");
        terminal.ProcessFrame();
        Assert.Equal("root $", console.Row(InputRow));
    }

    [Fact]
    public void ACompletionProviderSetFromAnotherThread_IsUsedByTab()
    {
        var provider = Substitute.For<ICompletionProvider>();
        provider.Complete(Arg.Any<string>(), Arg.Any<int>()).Returns(new CompletionResult(0, 1, "scan", ["scan"]));
        terminal.SetCompletionProvider(provider);
        console.Type("s");
        console.Press(ConsoleKey.Tab);
        terminal.ProcessFrame();
        Assert.Equal("> scan", console.Row(InputRow));
    }

    [Fact]
    public void ALivePanel_ShowsItsBarAndDetailsUntilItsScopeIsDisposed()
    {
        var panel = new LivePanel("Study", () => 0.5, () => "earned 3", [new Hotkey(ConsoleKey.S, () => { }, "[S] stop")]);
        var scope = terminal.ShowLivePanel(panel);
        terminal.ProcessFrame();
        Assert.StartsWith("Study... [", console.Row(3));
        Assert.StartsWith("earned 3", console.Row(4));
        Assert.EndsWith("[S] stop", console.Row(4));
        scope.Dispose();
        terminal.ProcessFrame();
        Assert.DoesNotContain("Study", console.Row(3));
    }

    [Fact]
    public void AHotkeyOfTheLivePanel_WorksWhileACommandOwnsTheConsole()
    {
        var pressed = false;
        var panel = new LivePanel("Study", () => null, () => string.Empty, [new Hotkey(ConsoleKey.S, () => pressed = true)]);
        terminal.SetInputEnabled(false);
        terminal.ShowLivePanel(panel);
        console.Press(ConsoleKey.S);
        terminal.ProcessFrame();
        Assert.True(pressed);
    }

    [Fact]
    public async Task AFullScreenView_ReplacesTheScreenUntilItIsClosed()
    {
        var session = terminal.ShowFullScreen(new FullScreenView("Map", ["home"]));
        terminal.ProcessFrame();
        Assert.Equal("Map", console.Row(0));
        Assert.Equal("home", console.Row(1));
        console.Press(ConsoleKey.Escape);
        terminal.ProcessFrame();
        Assert.True(session.Closed.IsCompleted);
        Assert.Null(await session.Selection);
        Assert.Equal(">", console.Row(InputRow));
    }

    [Fact]
    public async Task ASelectableFullScreenView_InvertsTheSelectedOptionAndMovesTheHighlight()
    {
        var session = terminal.ShowFullScreen(new FullScreenView("Menu", ["History", "First", "Second"],
            "Enter confirm", SelectableLines: [1, 2]));
        terminal.ProcessFrame();
        Assert.True(console.IsInverted(2));
        Assert.False(console.IsInverted(3));
        console.Press(ConsoleKey.DownArrow);
        terminal.ProcessFrame();
        Assert.False(console.IsInverted(2));
        Assert.True(console.IsInverted(3));
        console.Press(ConsoleKey.Enter);
        terminal.ProcessFrame();
        Assert.Equal(1, await session.Selection);
    }

    [Fact]
    public async Task UpdatingAFullScreenView_CompletesOnlyAfterTheUiLoopAppliesIt()
    {
        var session = terminal.ShowFullScreen(new FullScreenView("Menu", ["first"], SelectableLines: [0]));
        terminal.ProcessFrame();
        console.Press(ConsoleKey.Enter);
        terminal.ProcessFrame();
        Assert.True(session.Selection.IsCompleted);

        var update = terminal.UpdateFullScreenAsync(
            session,
            new FullScreenView("Menu", ["second"], SelectableLines: [0]));

        Assert.False(update.IsCompleted);
        terminal.ProcessFrame();
        await update;

        Assert.False(session.Selection.IsCompleted);
        Assert.Equal("second", console.Row(1));
    }

    [Fact]
    public async Task KeysQueuedBeforeAFullScreenUpdateAreNotAppliedToTheNewView()
    {
        var session = terminal.ShowFullScreen(
            new FullScreenView("Menu", ["first", "second"], SelectableLines: [0, 1]));
        terminal.ProcessFrame();

        console.Press(ConsoleKey.Enter);
        terminal.ProcessFrame();
        Assert.True(session.Selection.IsCompleted);

        // This key arrives while the old selection has completed but before the
        // replacement view has been applied by the UI loop.
        console.Press(ConsoleKey.DownArrow);
        var update = terminal.UpdateFullScreenAsync(
            session,
            new FullScreenView("Menu", ["next first", "next second"], SelectableLines: [0, 1]));

        terminal.ProcessFrame();
        await update;

        Assert.False(session.Selection.IsCompleted);

        console.Press(ConsoleKey.Enter);
        terminal.ProcessFrame();
        Assert.Equal(0, await session.Selection);

        session.Dispose();
        terminal.ProcessFrame();
    }

    [Fact]
    public async Task AfterDisposal_WritesAreIgnoredAndSessionsCompleteAtOnce()
    {
        await terminal.DisposeAsync();
        terminal.WriteLine("late");
        var session = terminal.ShowFullScreen(new FullScreenView("Map", ["home"]));
        terminal.ProcessFrame();
        Assert.Equal(string.Empty, console.Row(4));
        Assert.True(session.Closed.IsCompleted);
        Assert.Null(await session.Selection);
    }

    [Fact]
    public async Task RunAsync_PreparesAndRestoresTheConsoleAndCanOnlyStartOnce()
    {
        var run = terminal.RunAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidOperationException>(() => terminal.RunAsync(TestContext.Current.CancellationToken));
        terminal.RequestStop();
        await run;
        Assert.True(console.Initialized);
        Assert.True(console.Restored);
    }

    [Fact]
    public async Task TheTextEditor_TakesTheScreenAndTheKeyboardAndReturnsTheKeptText()
    {
        console.Width = 80;
        var edited = terminal.EditTextAsync("a.cx", "hello");
        console.Press(ConsoleKey.End);
        console.Type("!");
        terminal.ProcessFrame();
        Assert.Contains("a.cx", console.Row(0));
        Assert.True(console.IsInverted(0));
        Assert.Equal("hello!", console.Row(1));
        Assert.Contains("Modified", console.Row(0));
        console.Keys(ConsoleKey.X, control: true);
        console.Press(ConsoleKey.Y);
        terminal.ProcessFrame();
        Assert.Equal("hello!", await edited);
        Assert.Equal(">", console.Row(InputRow));
    }

    [Fact]
    public void WhileTheTextEditorIsOpen_GlobalHotkeysDoNotFire()
    {
        var pressed = false;
        terminal.RegisterGlobalHotkey(new Hotkey(ConsoleKey.M, () => pressed = true, Modifiers: ConsoleModifiers.Control));
        _ = terminal.EditTextAsync("a.cx", string.Empty);
        console.Keys(ConsoleKey.M, control: true);
        terminal.ProcessFrame();
        Assert.False(pressed);
    }

    [Fact]
    public async Task StoppingTheTerminal_CancelsAnOpenTextEditor()
    {
        var run = terminal.RunAsync(TestContext.Current.CancellationToken);
        var edited = terminal.EditTextAsync("a.cx", "hello");
        terminal.RequestStop();
        await run;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => edited);
    }

    [Fact]
    public async Task AfterDisposal_TheTextEditorIsCanceledAtOnce()
    {
        await terminal.DisposeAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => terminal.EditTextAsync("a.cx", "hello"));
    }

    [Fact]
    public void Constructor_WithAnEmptyPrompt_Throws()
    {
        Assert.Throws<ArgumentException>(() => new ThreadSafeConsoleTerminal(console, prompt: string.Empty));
    }
}
