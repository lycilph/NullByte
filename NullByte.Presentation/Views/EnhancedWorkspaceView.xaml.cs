using System.Windows.Controls;

namespace NullByte.Presentation.Views;

public partial class EnhancedWorkspaceView : UserControl
{
    public EnhancedWorkspaceView()
    {
        InitializeComponent();
    }

    public void FocusActiveSurface() => TerminalSurface.FocusActiveSurface();
}
