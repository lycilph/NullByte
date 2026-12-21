using NullByte.Presentation.ViewModels;
using System.Windows.Controls;

namespace NullByte.Presentation.Views;

public partial class EnhancedShellView : UserControl
{
    public EnhancedShellView()
    {
        InitializeComponent();
    }

    public void FocusActiveSurface()
    {
        if (DataContext is EnhancedShellViewModel { IsWorkspacePage: true })
            WorkspaceView.FocusActiveSurface();
    }
}
