using Nodify;
using System.Windows;
using System.Windows.Input;

namespace NullByte.Presentation.Shared.Controls;

/// <summary>
/// WPF-only helper translating a node drag over a Nodify editor into graph-space moves.
/// </summary>
internal sealed class GraphNodeDragController
{
    private NodifyEditor? editor;
    private UIElement? captureElement;
    private Action<double, double>? move;
    private Point offset;

    public bool IsDragging { get; private set; }

    public bool HasMoved { get; private set; }

    public void Begin(
        NodifyEditor editor,
        UIElement captureElement,
        double nodeX,
        double nodeY,
        MouseButtonEventArgs args,
        Action<double, double> move)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(captureElement);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(move);

        var location = editor.GetLocationInsideEditor(args);
        offset = new Point(location.X - nodeX, location.Y - nodeY);
        this.editor = editor;
        this.captureElement = captureElement;
        this.move = move;
        HasMoved = false;
        IsDragging = true;
        captureElement.CaptureMouse();
    }

    public void Move(MouseEventArgs args)
    {
        if (!IsDragging || editor is null || move is null || args.LeftButton != MouseButtonState.Pressed)
            return;
        var location = editor.GetLocationInsideEditor(args);
        var x = location.X - offset.X;
        var y = location.Y - offset.Y;
        HasMoved = true;
        move(x, y);
        args.Handled = true;
    }

    public void End()
    {
        if (!IsDragging)
            return;
        IsDragging = false;
        var element = captureElement;
        captureElement = null;
        editor = null;
        move = null;
        if (element is { IsMouseCaptured: true })
            element.ReleaseMouseCapture();
    }
}
