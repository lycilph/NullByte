using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NullByte.Presentation.Interfaces.Enhanced.Editor;

namespace NullByte.Presentation.Interfaces.Enhanced.Views.Editor;

public partial class EditorShortcutsDialogView : UserControl
{
    public EditorShortcutsDialogView()
    {
        InitializeComponent();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorShortcutsDialogViewModel)
            ConfirmButton.Focus();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || DataContext is not EditorShortcutsDialogViewModel viewModel)
            return;

        if (viewModel.CancelCommand.CanExecute(null))
        {
            e.Handled = true;
            viewModel.CancelCommand.Execute(null);
        }
    }
}
