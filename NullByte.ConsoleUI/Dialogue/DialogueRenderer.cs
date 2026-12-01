using NullByte.ConsoleUI.Terminal;
using NullByte.Core.Narrative.Dialogue;

namespace NullByte.ConsoleUI.Dialogue;

/// <summary>Converts a host-neutral dialogue view into the terminal's full-screen representation.</summary>
public static class DialogueRenderer
{
    public static FullScreenView Render(
        DialogueView view,
        int selectedIndex,
        int width,
        int height,
        Func<ConsoleKeyInfo, int, int, FullScreenView?> keyHandler,
        Action onClose,
        Func<int, int, FullScreenView> layoutFactory)
    {
        var layout = DialogueLayout.Create(view, width, height, selectedIndex);
        return new FullScreenView(
            string.Empty,
            layout.Lines,
            "↑/↓ Select · Enter Choose · 1-9 Choose · Esc Close",
            FocusY: layout.FocusY,
            InvertedRows: layout.InvertedRows,
            KeyHandler: keyHandler,
            OnClose: onClose,
            LayoutFactory: layoutFactory,
            Color: TerminalColors.Narrative,
            HasMatrixRainBackground: true);
    }
}
