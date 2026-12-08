using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.Views.Dialogs;

public enum SystemMessageDialogKind
{
    Information,
    Error,
    Confirmation
}

public partial class SystemMessageDialogView : UserControl
{
    private readonly SystemMessageDialogKind kind;

    public SystemMessageDialogView(string title, string message, SystemMessageDialogKind kind)
    {
        InitializeComponent();

        this.kind = kind;
        MessageTitle.Text = title;
        MessageText.Text = message;

        switch (kind)
        {
            case SystemMessageDialogKind.Information:
                DialogHeader.Text = "NULLBYTE  //  SYSTEM MESSAGE";
                break;
            case SystemMessageDialogKind.Error:
                DialogHeader.Text = "NULLBYTE  //  SYSTEM ERROR";
                InformationIcon.Visibility = Visibility.Collapsed;
                ErrorIcon.Visibility = Visibility.Visible;
                break;
            case SystemMessageDialogKind.Confirmation:
                DialogHeader.Text = "NULLBYTE  //  CONFIRM ACTION";
                InformationIcon.Visibility = Visibility.Collapsed;
                ConfirmationIcon.Visibility = Visibility.Visible;
                CancelButton.Visibility = Visibility.Visible;
                AcknowledgeButton.Content = "YES";
                AcknowledgeButton.MinWidth = 100;
                AcknowledgeButton.IsDefault = true;
                break;
        }
    }

    public event Action<bool>? Completed;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (kind == SystemMessageDialogKind.Confirmation)
            CancelButton.Focus();
        else
            AcknowledgeButton.Focus();
    }

    private void OnAcknowledgeClick(object sender, RoutedEventArgs e) =>
        Completed?.Invoke(true);

    private void OnCancelClick(object sender, RoutedEventArgs e) =>
        Completed?.Invoke(false);

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        e.Handled = true;
        Completed?.Invoke(kind != SystemMessageDialogKind.Confirmation);
    }
}
