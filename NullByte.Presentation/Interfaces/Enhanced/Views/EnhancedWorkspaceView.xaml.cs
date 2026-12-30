using System.Windows.Controls;
using NullByte.Presentation.Shared.Controls;

namespace NullByte.Presentation.Interfaces.Enhanced.Views;

public partial class EnhancedWorkspaceView : UserControl
{
    public EnhancedWorkspaceView()
    {
        InitializeComponent();
    }

    public void FocusActiveSurface() => TerminalSurface.FocusActiveSurface();
}
