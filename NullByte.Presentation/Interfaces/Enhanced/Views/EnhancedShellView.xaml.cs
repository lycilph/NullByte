using System.Windows.Controls;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Shared.Controls;

namespace NullByte.Presentation.Interfaces.Enhanced.Views;

public partial class EnhancedShellView : UserControl, IFocusableShell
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
