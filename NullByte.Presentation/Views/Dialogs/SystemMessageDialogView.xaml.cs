using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.Views.Dialogs;

public partial class SystemMessageDialogView : UserControl
{
    public SystemMessageDialogView(string title, string message)
    {
        InitializeComponent();
        MessageTitle.Text = title;
        MessageText.Text = message;
    }

    public event EventHandler? AcknowledgeRequested;

    private void OnLoaded(object sender, RoutedEventArgs e) =>
        AcknowledgeButton.Focus();

    private void OnAcknowledgeClick(object sender, RoutedEventArgs e) =>
        AcknowledgeRequested?.Invoke(this, EventArgs.Empty);

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        e.Handled = true;
        AcknowledgeRequested?.Invoke(this, EventArgs.Empty);
    }
}
