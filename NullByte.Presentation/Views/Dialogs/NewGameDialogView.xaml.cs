using NullByte.Presentation.Dialogs;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.Presentation.Views.Dialogs;

public partial class NewGameDialogView : UserControl
{
    public NewGameDialogView()
    {
        InitializeComponent();
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => TutorialOption.Focus();

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || DataContext is not NewGameDialogViewModel viewModel)
            return;

        if (viewModel.CancelCommand.CanExecute(null))
        {
            e.Handled = true;
            viewModel.CancelCommand.Execute(null);
        }
    }
}
