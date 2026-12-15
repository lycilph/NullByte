using NullByte.Domain.Progression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.Views.Dialogs;

public partial class NewGameDialogView : UserControl
{
    public NewGameDialogView(string title, string message)
    {
        InitializeComponent();
        MessageTitle.Text = title;
        MessageText.Text = message;
    }

    public event Action<ProgressionMode?>? Completed;

    private void OnLoaded(object sender, RoutedEventArgs e) => TutorialOption.Focus();

    private void OnStartClick(object sender, RoutedEventArgs e) =>
        Completed?.Invoke(FreeplayOption.IsChecked == true
            ? ProgressionMode.Freeplay
            : ProgressionMode.Tutorial);

    private void OnCancelClick(object sender, RoutedEventArgs e) =>
        Completed?.Invoke(null);

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        e.Handled = true;
        Completed?.Invoke(null);
    }
}
