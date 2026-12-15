using NullByte.Presentation.Views.Startup;
using NullByte.ViewModels.Workspace;
using NullByte.ViewModels.Workspace.Activities;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.Views.Dialogs;

/// <summary>
/// Live-bound focused-activity dialog content: matrix rain over a dimmed
/// background with the activity panel on top. Escape is the keyboard
/// equivalent of the Background button; the panel otherwise stays until the
/// activity leaves focused mode.
/// </summary>
public partial class ActiveActivityDialogView : UserControl
{
    public ActiveActivityDialogView()
    {
        InitializeComponent();
        RootGrid.Children.Insert(1, new MatrixRainSurface());
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => BackgroundButton.Focus();

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        if (DataContext is ActiveActivityViewModel viewModel && viewModel.BackgroundCommand.CanExecute(null))
        {
            e.Handled = true;
            viewModel.BackgroundCommand.Execute(null);
        }
    }
}
