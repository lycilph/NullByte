using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace NullByte.ContentEditor.Views.Workspace;

public partial class WorkspaceView : UserControl
{
    public WorkspaceView() => InitializeComponent();

    private void WorkspaceView_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.K)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Oem2 && !SearchBox.IsKeyboardFocusWithin)
        {
            SearchBox.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.IsKeyboardFocusWithin)
        {
            SearchBox.Clear();
            CatalogGrid.Focus();
            e.Handled = true;
        }
    }

    private void WorkspaceSurface_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var splitterHeight = e.NewSize.Height * 0.9;
        LeftPanelSplitter.Height = splitterHeight;
        RightPanelSplitter.Height = splitterHeight;
    }
}
