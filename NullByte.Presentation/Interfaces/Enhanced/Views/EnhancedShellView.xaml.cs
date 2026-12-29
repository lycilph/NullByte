using System.Windows.Controls;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;

namespace NullByte.Presentation.Interfaces.Enhanced.Views;

public partial class EnhancedShellView : UserControl
{
    public EnhancedShellView()
    {
        InitializeComponent();
    }

    public void FocusActiveSurface()
    {
        if (DataContext is EnhancedShellViewModel { IsEditorActive: true })
            EditorView.FocusActiveSurface();
        else if (DataContext is EnhancedShellViewModel { IsWorkspacePage: true })
            WorkspaceView.FocusActiveSurface();
    }
}
