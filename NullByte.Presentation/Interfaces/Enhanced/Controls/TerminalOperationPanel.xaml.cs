using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.Presentation.Interfaces.Enhanced.Controls;

public partial class TerminalOperationPanel : UserControl
{
    public static readonly DependencyProperty OperationProperty = DependencyProperty.Register(
        nameof(Operation),
        typeof(TerminalOperationViewModel),
        typeof(TerminalOperationPanel),
        new PropertyMetadata(null));

    private Window? hookedWindow;

    public TerminalOperationPanel()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public TerminalOperationViewModel? Operation
    {
        get => (TerminalOperationViewModel?)GetValue(OperationProperty);
        set => SetValue(OperationProperty, value);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow(this);
        if (ReferenceEquals(window, hookedWindow))
            return;

        UnhookWindow();
        hookedWindow = window;
        if (hookedWindow is not null)
            hookedWindow.PreviewKeyDown += OnWindowPreviewKeyDown;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => UnhookWindow();

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.C || Keyboard.Modifiers != ModifierKeys.Control)
            return;
        if (!IsVisible || Operation is not { IsActive: true } operation)
            return;
        // Leave Ctrl+C as copy when text is selected, e.g. in the debug panel.
        if (Keyboard.FocusedElement is TextBox { SelectionLength: > 0 })
            return;

        e.Handled = true;
        operation.CancelCommand.Execute(null);
    }

    private void UnhookWindow()
    {
        if (hookedWindow is null)
            return;
        hookedWindow.PreviewKeyDown -= OnWindowPreviewKeyDown;
        hookedWindow = null;
    }
}
