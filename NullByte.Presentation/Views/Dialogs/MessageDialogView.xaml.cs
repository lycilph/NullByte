using NullByte.Presentation.Dialogs;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.Presentation.Views.Dialogs;

public partial class MessageDialogView : UserControl
{
    public MessageDialogView()
    {
        InitializeComponent();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MessageDialogViewModel viewModel)
            return;

        if (viewModel.IsConfirmation)
            CancelButton.Focus();
        else
            ConfirmButton.Focus();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || DataContext is not MessageDialogViewModel viewModel)
            return;

        if (viewModel.CancelCommand.CanExecute(null))
        {
            e.Handled = true;
            viewModel.CancelCommand.Execute(null);
        }
    }
}
