using NullByte.ConsoleUI.Terminal;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class TerminalStateTests
{
    private readonly TerminalState state = new("> ", 100, 20, null, _ => { });
    private static ConsoleKeyInfo Key(ConsoleKey key, char character = '\0') => new(character, key, false, false, false);
    private bool Handle(ConsoleKeyInfo key) => state.HandleKey(key, 39, 10);
    private static LivePanel PanelWith(params Hotkey[] hotkeys) => new("Panel", () => 0.5, () => "detail", hotkeys);

    [Fact]
    public void GlobalHotkey_IsHandledBeforeTheInputLine()
    {
        var pressed = 0;
        state.RegisterGlobalHotkey(new Hotkey(ConsoleKey.S, () => pressed++));
        Handle(Key(ConsoleKey.S, 's'));
        Assert.Equal(1, pressed);
        Assert.Equal(string.Empty, state.Editor.Text);
    }

    [Fact]
    public void RegisteringTheSameHotkeyTwice_KeepsOne()
    {
        var pressed = 0;
        var hotkey = new Hotkey(ConsoleKey.S, () => pressed++);
        state.RegisterGlobalHotkey(hotkey);
        state.RegisterGlobalHotkey(hotkey);
        Handle(Key(ConsoleKey.S));
        Assert.Equal(1, pressed);
    }

    [Fact]
    public void PanelHotkey_OnlyWorksWhileACommandOwnsTheConsole()
    {
        var pressed = 0;
        state.LivePanel = PanelWith(new Hotkey(ConsoleKey.S, () => pressed++));
        Handle(Key(ConsoleKey.S, 's'));
        Assert.Equal(0, pressed);
        Assert.Equal("s", state.Editor.Text);
        state.Editor.SetEnabled(false);
        Handle(Key(ConsoleKey.S, 's'));
        Assert.Equal(1, pressed);
    }

    [Fact]
    public void AFailingHotkey_IsReportedInTheOutputAndRequestsARedraw()
    {
        state.RegisterGlobalHotkey(new Hotkey(ConsoleKey.S, () => throw new InvalidOperationException("boom")));
        var redraw = Handle(Key(ConsoleKey.S));
        Assert.True(redraw);
        Assert.Equal("Hotkey failed: boom", state.History.Lines[^1].Text);
    }

    [Fact]
    public void FullScreen_TakesKeysBeforeTheInputLineAndGlobalHotkeys()
    {
        var pressed = 0;
        state.RegisterGlobalHotkey(new Hotkey(ConsoleKey.A, () => pressed++));
        var session = new FullScreenSession(() => { });
        state.FullScreen.Show(new FullScreenView("Dialogue", ["a"], SelectableLines: [0]), session);
        Handle(Key(ConsoleKey.A, 'a'));
        Assert.Equal(0, pressed);
        Assert.Equal(string.Empty, state.Editor.Text);
        Handle(Key(ConsoleKey.Escape));
        Assert.False(state.FullScreen.IsActive);
        Assert.True(session.Closed.IsCompleted);
    }

    [Fact]
    public void InformationalFullScreen_AllowsGlobalHotkeysBeforeHandlingNavigation()
    {
        var pressed = 0;
        state.RegisterGlobalHotkey(new Hotkey(ConsoleKey.M, () => pressed++, Modifiers: ConsoleModifiers.Control));
        var session = new FullScreenSession(() => { });
        state.FullScreen.Show(new FullScreenView("Map", ["map"]), session);

        Handle(new ConsoleKeyInfo('m', ConsoleKey.M, false, false, true));

        Assert.Equal(1, pressed);
        Assert.True(state.FullScreen.IsActive);
        Handle(Key(ConsoleKey.Escape));
        Assert.True(session.Closed.IsCompleted);
    }

    [Fact]
    public void HidingAnOlderLivePanel_KeepsTheNewerOne()
    {
        var older = PanelWith();
        var newer = PanelWith();
        new ShowLivePanelRequest(older).Apply(state);
        new ShowLivePanelRequest(newer).Apply(state);
        var redraw = new HideLivePanelRequest(older).Apply(state);
        Assert.False(redraw);
        Assert.Same(newer, state.LivePanel);
    }

    [Fact]
    public void DisablingInput_ThrowsAwayTypedText()
    {
        Handle(Key(ConsoleKey.A, 'a'));
        new SetInputEnabledRequest(false).Apply(state);
        Assert.Equal(string.Empty, state.Editor.Text);
    }

    [Fact]
    public void AppendLinesRequest_AddsEveryLineInOrder()
    {
        new AppendLinesRequest(["one", "two"], ConsoleColor.Cyan).Apply(state);
        Assert.Equal(["one", "two"], state.History.Lines.Select(line => line.Text));
        Assert.All(state.History.Lines, line => Assert.Equal(ConsoleColor.Cyan, line.Color));
    }

    [Fact]
    public void ProgressAndLivePanel_NeedContinuousRedraw()
    {
        Assert.False(state.NeedsContinuousRedraw);
        new StartProgressRequest("Working", () => 0.5).Apply(state);
        Assert.True(state.NeedsContinuousRedraw);
        StopProgressRequest.Instance.Apply(state);
        Assert.False(state.NeedsContinuousRedraw);
    }
}
