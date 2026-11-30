using NullByte.ConsoleUI.Terminal.TabCompletion;

namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// A change to the terminal that any thread may ask for. It is queued and applied on the UI loop
/// thread, which is the only one that touches <see cref="TerminalState"/>.
/// </summary>
/// <remarks>
/// A new kind of change is a new record here: it says how it is applied, so there is no central
/// switch to forget.
/// </remarks>
internal abstract record TerminalRequest
{
    /// <summary>Applies the change on the UI loop thread. Returns whether the screen has to be redrawn.</summary>
    public abstract bool Apply(TerminalState state);
}

internal sealed record AppendLinesRequest(IReadOnlyList<string> Lines, ConsoleColor Color) : TerminalRequest
{
    public override bool Apply(TerminalState state)
    {
        foreach (var line in Lines)
            state.History.Add(line, Color);

        return true;
    }
}

internal sealed record ClearRequest : TerminalRequest
{
    public static ClearRequest Instance { get; } = new();

    public override bool Apply(TerminalState state)
    {
        state.History.Clear();
        return true;
    }
}

internal sealed record SetPromptRequest(string Prompt) : TerminalRequest
{
    public override bool Apply(TerminalState state)
    {
        state.Editor.Prompt = Prompt;
        return true;
    }
}

internal sealed record SetCompletionProviderRequest(ICompletionProvider Provider) : TerminalRequest
{
    public override bool Apply(TerminalState state)
    {
        state.Editor.CompletionProvider = Provider;
        return false;
    }
}

internal sealed record SetInputEnabledRequest(bool Enabled) : TerminalRequest
{
    public override bool Apply(TerminalState state)
    {
        state.Editor.SetEnabled(Enabled);
        return true;
    }
}

internal sealed record StartProgressRequest(string Label, Func<double> Progress) : TerminalRequest
{
    public override bool Apply(TerminalState state)
    {
        state.Progress.Start(Label, Progress);
        return true;
    }
}

internal sealed record StopProgressRequest : TerminalRequest
{
    public static StopProgressRequest Instance { get; } = new();

    public override bool Apply(TerminalState state)
    {
        state.Progress.Stop();
        return true;
    }
}

internal sealed record ShowLivePanelRequest(LivePanel Panel) : TerminalRequest
{
    public override bool Apply(TerminalState state)
    {
        state.LivePanel = Panel;
        return true;
    }
}

internal sealed record HideLivePanelRequest(LivePanel Panel) : TerminalRequest
{
    public override bool Apply(TerminalState state)
    {
        // Only the panel that is showing can be hidden: a late hide never removes a newer panel.
        if (!ReferenceEquals(state.LivePanel, Panel))
            return false;

        state.LivePanel = null;
        return true;
    }
}

internal sealed record RegisterGlobalHotkeyRequest(Hotkey Hotkey) : TerminalRequest
{
    public override bool Apply(TerminalState state)
    {
        state.RegisterGlobalHotkey(Hotkey);
        return false;
    }
}

internal sealed record ShowFullScreenRequest(FullScreenView View, FullScreenSession Session) : TerminalRequest
{
    public override bool Apply(TerminalState state)
    {
        state.FullScreen.Show(View, Session);
        return true;
    }
}

internal sealed record HideFullScreenRequest(FullScreenSession Session) : TerminalRequest
{
    public override bool Apply(TerminalState state) => state.FullScreen.Hide(Session);
}

internal sealed record SuspendRequest : TerminalRequest
{
    public static SuspendRequest Instance { get; } = new();

    public override bool Apply(TerminalState state)
    {
        state.Suspended = true;
        return false;
    }
}

internal sealed record ResumeRequest : TerminalRequest
{
    public static ResumeRequest Instance { get; } = new();

    public override bool Apply(TerminalState state)
    {
        state.Suspended = false;
        return true;
    }
}
